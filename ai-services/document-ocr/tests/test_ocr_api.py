import io
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

import fitz
from fastapi.testclient import TestClient
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import app as ocr_app
from ocr_ai import local_extraction


class FakeOcrEngine:
    def __init__(self, text="BILL OF LADING\nSHIPPER: Example Ltd"):
        self.text = text
        self.calls = 0

    def ocr(self, _path, cls=True):
        self.calls += 1
        if not self.text:
            return [[]]
        return [[[[0, 0], (self.text, 0.99)]]]


def make_pdf(page_count=2):
    document = fitz.open()
    for index in range(page_count):
        page = document.new_page()
        page.insert_text((72, 72), f"BILL OF LADING PAGE {index + 1}")
    data = document.tobytes()
    document.close()
    return data


def make_image(format_name="PNG"):
    image = Image.new("RGB", (80, 60), "white")
    output = io.BytesIO()
    image.save(output, format=format_name)
    return output.getvalue()


def make_multipage_tiff(page_count=2):
    frames = [Image.new("RGB", (80, 60), "white" if i % 2 == 0 else "black")
              for i in range(page_count)]
    output = io.BytesIO()
    frames[0].save(output, format="TIFF", save_all=True, append_images=frames[1:])
    return output.getvalue()


class OcrEndpointTests(unittest.TestCase):
    def setUp(self):
        self.client = TestClient(ocr_app.app)
        self.engine = FakeOcrEngine()
        self.engine_patch = patch.object(ocr_app, "get_engine", return_value=self.engine)
        self.fallback_patch = patch.object(
            ocr_app, "extract_with_fallback",
            return_value=(
                local_extraction(
                    "BillOfLading", 0.9,
                    {"billOfLadingNumber": "BL-TEST", "containerNumbers": [],
                     "shipper": None, "consignee": None, "packageCount": None,
                     "grossWeight": None, "netWeight": None, "volume": None},
                ),
                "rules", None, [],
            ),
        )
        self.engine_patch.start()
        self.fallback_patch.start()
        self.addCleanup(self.engine_patch.stop)
        self.addCleanup(self.fallback_patch.stop)

    def test_pdf_upload_processes_every_page(self):
        response = self.client.post(
            "/ocr", files={"file": ("multi.pdf", make_pdf(2), "application/pdf")}
        )
        self.assertEqual(200, response.status_code)
        self.assertEqual(2, response.json()["pageCount"])
        self.assertEqual(2, self.engine.calls)

    def test_multipage_tiff_processes_every_frame(self):
        response = self.client.post(
            "/ocr", files={"file": ("scan.tiff", make_multipage_tiff(), "image/tiff")}
        )
        self.assertEqual(200, response.status_code)
        self.assertEqual(2, response.json()["pageCount"])
        self.assertEqual(2, self.engine.calls)

    def test_pdf_over_page_limit_is_rejected_before_ocr(self):
        response = self.client.post(
            "/ocr", files={"file": ("too-many.pdf", make_pdf(16), "application/pdf")}
        )
        self.assertEqual(413, response.status_code)
        self.assertEqual(0, self.engine.calls)

    def test_tiff_over_frame_limit_is_rejected_before_ocr(self):
        response = self.client.post(
            "/ocr", files={"file": ("too-many.tiff", make_multipage_tiff(16), "image/tiff")}
        )
        self.assertEqual(413, response.status_code)
        self.assertEqual(0, self.engine.calls)

    def test_empty_ocr_text_returns_unprocessable_entity(self):
        self.engine.text = ""
        response = self.client.post(
            "/ocr", files={"file": ("blank.png", make_image(), "image/png")}
        )
        self.assertEqual(422, response.status_code)
        self.assertEqual(1, self.engine.calls)

    def test_long_ocr_text_is_capped_and_explicitly_flagged(self):
        self.engine.text = "B" * 50050
        response = self.client.post(
            "/ocr", files={"file": ("long.png", make_image(), "image/png")}
        )
        self.assertEqual(200, response.status_code)
        self.assertEqual(50000, len(response.json()["fullText"]))
        self.assertTrue(response.json()["fullTextTruncated"])
        self.assertTrue(any("50.000 ký tự" in warning for warning in response.json()["warnings"]))

    def test_single_image_upload_is_supported(self):
        response = self.client.post(
            "/ocr", files={"file": ("scan.png", make_image(), "image/png")}
        )
        self.assertEqual(200, response.status_code)
        self.assertEqual(1, response.json()["pageCount"])

    def test_corrupt_image_returns_422_not_internal_server_error(self):
        response = self.client.post(
            "/ocr", files={"file": ("broken.png", b"not-an-image", "image/png")}
        )
        self.assertEqual(422, response.status_code)

    def test_corrupt_pdf_returns_422_not_internal_server_error(self):
        response = self.client.post(
            "/ocr", files={"file": ("broken.pdf", b"not-a-pdf", "application/pdf")}
        )
        self.assertEqual(422, response.status_code)

    def test_unsupported_extension_is_rejected_before_ocr(self):
        response = self.client.post(
            "/ocr", files={"file": ("notes.txt", b"text", "text/plain")}
        )
        self.assertEqual(400, response.status_code)
        self.assertEqual(0, self.engine.calls)

    def test_empty_upload_is_rejected(self):
        response = self.client.post(
            "/ocr", files={"file": ("empty.pdf", b"", "application/pdf")}
        )
        self.assertEqual(413, response.status_code)


if __name__ == "__main__":
    unittest.main()
