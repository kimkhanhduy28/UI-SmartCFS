from __future__ import annotations

import io
import tempfile
from pathlib import Path
from typing import Any

import fitz
from fastapi import FastAPI, File, HTTPException, UploadFile
from PIL import Image
from paddleocr import PaddleOCR

from ocr_helpers import detect_type, extract_fields
from ocr_schema import OcrResponse
from ocr_ai import extract_with_openai, local_extraction, openai_is_configured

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


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "healthy", "service": "document-ocr"}


@app.post("/ocr", response_model=OcrResponse)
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
        extraction = local_extraction(document_type, type_confidence, extract_fields(full_text))
        provider = "rules"
        model_name = None
        warnings: list[str] = []

        if openai_is_configured():
            try:
                extraction, model_name = await extract_with_openai(full_text)
                provider = "openai"
            except Exception as exc:
                # Keep the local OCR result available for human review.
                # Never expose API keys, provider payloads, or raw exception text.
                warnings.append(f"OpenAI extraction unavailable ({type(exc).__name__}); rule-based extraction was used.")

        return {
            "fileName": name,
            "documentType": extraction.documentType,
            "documentTypeConfidence": extraction.documentTypeConfidence,
            "pageCount": len(pages),
            "extractedFields": extraction.extractedFields.model_dump(),
            "fullText": full_text[:50000],
            "reviewRequired": True,
            "engine": "PaddleOCR",
            "extractionProvider": provider,
            "extractionModel": model_name,
            "confidenceByField": extraction.confidenceByField,
            "warnings": warnings,
        }
    except HTTPException:
        raise
    except Exception as exc:
        raise HTTPException(500, f"OCR processing failed: {type(exc).__name__}") from exc
