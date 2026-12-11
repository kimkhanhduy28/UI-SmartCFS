from __future__ import annotations

import io
import re
import tempfile
from pathlib import Path
from typing import Any

import fitz
from fastapi import FastAPI, File, HTTPException, UploadFile
from PIL import Image
from paddleocr import PaddleOCR

app = FastAPI(title="U&I Smart CFS Document OCR", version="1.0.0")
ocr_engine: PaddleOCR | None = None
MAX_BYTES = 20 * 1024 * 1024
ALLOWED = {".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff"}


def get_engine() -> PaddleOCR:
    global ocr_engine
    if ocr_engine is None:
        ocr_engine = PaddleOCR(use_angle_cls=True, lang="en", show_log=False)
    return ocr_engine


def pages_from_bytes(data: bytes, extension: str) -> list[Image.Image]:
    if extension == ".pdf":
        with fitz.open(stream=data, filetype="pdf") as pdf:
            if pdf.page_count > 15:
                raise HTTPException(413, "PDF vượt quá giới hạn 15 trang.")
            pages: list[Image.Image] = []
            for page in pdf:
                rendered = page.get_pixmap(matrix=fitz.Matrix(2, 2)).tobytes("png")
                with Image.open(io.BytesIO(rendered)) as image:
                    pages.append(image.convert("RGB"))
            return pages
    image = Image.open(io.BytesIO(data)).convert("RGB")
    return [image]


def detect_type(text: str) -> tuple[str, float]:
    value = text.lower()
    scores = {
        "BillOfLading": sum(term in value for term in ("bill of lading", "shipper", "consignee", "notify party")),
        "PackingList": sum(term in value for term in ("packing list", "gross weight", "net weight", "packages")),
        "CargoManifest": sum(term in value for term in ("cargo manifest", "manifest", "voyage", "container list")),
        "CommercialInvoice": sum(term in value for term in ("commercial invoice", "invoice no", "unit price", "amount")),
    }
    best = max(scores, key=scores.get)
    score = scores[best]
    return (best, min(0.99, 0.55 + score * 0.1)) if score else ("Unknown", 0.0)


def first(patterns: list[str], text: str) -> str | None:
    for pattern in patterns:
        match = re.search(pattern, text, re.IGNORECASE | re.MULTILINE)
        if match:
            return match.group(1).strip(" :#-\t")
    return None


def extract_fields(text: str) -> dict[str, Any]:
    containers = sorted(set(re.findall(r"\b[A-Z]{4}\s?\d{7}\b", text.upper())))
    return {
        "billOfLadingNumber": first([
            r"(?:B/L\s*(?:NO\.?|NUMBER)?|BILL OF LADING\s*(?:NO\.?|NUMBER)?)\s*[:#-]?\s*([A-Z0-9/-]{5,})"
        ], text),
        "containerNumbers": containers,
        "shipper": first([r"SHIPPER\s*[:\n]+([^\n]{3,100})"], text),
        "consignee": first([r"CONSIGNEE\s*[:\n]+([^\n]{3,100})"], text),
        "packageCount": first([r"(?:TOTAL\s+)?(?:NO\.?\s+OF\s+)?PACKAGES?\s*[:#-]?\s*([0-9,]+)"], text),
        "grossWeight": first([r"GROSS\s+WEIGHT\s*[:#-]?\s*([0-9,.]+\s*(?:KGS?|KG|LBS?)?)"], text),
        "netWeight": first([r"NET\s+WEIGHT\s*[:#-]?\s*([0-9,.]+\s*(?:KGS?|KG|LBS?)?)"], text),
        "volume": first([r"(?:MEASUREMENT|VOLUME)\s*[:#-]?\s*([0-9,.]+\s*(?:CBM|M3)?)"], text),
    }


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "healthy", "service": "document-ocr"}


@app.post("/ocr")
async def recognize(file: UploadFile = File(...)) -> dict[str, Any]:
    name = Path(file.filename or "document").name
    extension = Path(name).suffix.lower()
    if extension not in ALLOWED:
        raise HTTPException(400, "Chỉ hỗ trợ PDF, PNG, JPG, JPEG, TIF và TIFF.")
    data = await file.read(MAX_BYTES + 1)
    if not data or len(data) > MAX_BYTES:
        raise HTTPException(413, "Tệp rỗng hoặc vượt quá giới hạn 20 MB.")
    try:
        pages = pages_from_bytes(data, extension)
        engine = get_engine()
        page_texts: list[str] = []
        for page in pages:
            # Use a temporary directory instead of an open NamedTemporaryFile:
            # PaddleOCR reopens the image by path, which fails on Windows while
            # NamedTemporaryFile's handle is still open.
            with tempfile.TemporaryDirectory() as temp_dir:
                image_path = Path(temp_dir) / "page.png"
                page.save(image_path, format="PNG")
                result = engine.ocr(str(image_path), cls=True)
            lines = []
            for block in result or []:
                for item in block or []:
                    if len(item) > 1 and item[1] and item[1][0]:
                        lines.append(str(item[1][0]))
            page_texts.append("\n".join(lines))
        full_text = "\n\n".join(page_texts).strip()
        if not full_text:
            raise HTTPException(422, "Không nhận diện được nội dung. Hãy thử ảnh rõ nét hơn.")
        document_type, type_confidence = detect_type(full_text)
        return {
            "fileName": name,
            "documentType": document_type,
            "documentTypeConfidence": type_confidence,
            "pageCount": len(pages),
            "extractedFields": extract_fields(full_text),
            "fullText": full_text[:50000],
            "reviewRequired": True,
            "engine": "PaddleOCR",
        }
    except HTTPException:
        raise
    except Exception as exc:
        raise HTTPException(500, f"OCR processing failed: {type(exc).__name__}") from exc
