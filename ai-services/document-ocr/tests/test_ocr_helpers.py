import os
import sys
import unittest
from unittest.mock import AsyncMock, patch
from unittest.mock import patch
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from ocr_helpers import detect_type, extract_fields, first
from ocr_schema import AIExtraction, ExtractedFields, OcrResponse
from ocr_ai import openai_is_configured, local_extraction, _strict_response_schema, extract_with_fallback


class OcrHelperTests(unittest.TestCase):
    def test_detects_supported_document_types(self):
        cases = [
            ("BILL OF LADING\nSHIPPER\nCONSIGNEE", "BillOfLading"),
            ("PACKING LIST\nGROSS WEIGHT\nNET WEIGHT", "PackingList"),
            ("CARGO MANIFEST\nVOYAGE\nCONTAINER LIST", "CargoManifest"),
            ("COMMERCIAL INVOICE\nINVOICE NO\nUNIT PRICE", "CommercialInvoice"),
        ]
        for text, expected in cases:
            with self.subTest(document_type=expected):
                actual, confidence = detect_type(text)
                self.assertEqual(expected, actual)
                self.assertGreater(confidence, 0)
                self.assertLessEqual(confidence, 0.99)

    def test_unknown_document_has_zero_confidence(self):
        self.assertEqual(("Unknown", 0.0), detect_type("unclassified warehouse note"))

    def test_extracts_common_cfs_fields_and_deduplicates_containers(self):
        text = """BILL OF LADING NO: BL-2026-001
SHIPPER: Example Export Company
CONSIGNEE: Example Import Company
CONTAINER: ABCD1234567
CONTAINER: WXYZ7654321
CONTAINER: ABCD1234567
TOTAL PACKAGES: 120
GROSS WEIGHT: 1,250 KGS
NET WEIGHT: 1,100 KGS
MEASUREMENT: 12.5 CBM
"""
        fields = extract_fields(text)
        self.assertEqual("BL-2026-001", fields["billOfLadingNumber"])
        self.assertEqual(["ABCD1234567", "WXYZ7654321"], fields["containerNumbers"])
        self.assertEqual("Example Export Company", fields["shipper"])
        self.assertEqual("Example Import Company", fields["consignee"])
        self.assertEqual("120", fields["packageCount"])
        self.assertEqual("1,250 KGS", fields["grossWeight"])
        self.assertEqual("1,100 KGS", fields["netWeight"])
        self.assertEqual("12.5 CBM", fields["volume"])

    def test_missing_fields_remain_null_instead_of_being_guessed(self):
        fields = extract_fields("WAREHOUSE RECEIVING NOTE")
        self.assertEqual(
            {
                "billOfLadingNumber": None,
                "containerNumbers": [],
                "shipper": None,
                "consignee": None,
                "packageCount": None,
                "grossWeight": None,
                "netWeight": None,
                "volume": None,
            },
            fields,
        )


    def test_response_schema_accepts_complete_ocr_payload(self):
        payload = {
            "fileName": "BL-2026-001.pdf",
            "documentType": "BillOfLading",
            "documentTypeConfidence": 0.85,
            "pageCount": 2,
            "extractedFields": {
                "billOfLadingNumber": "BL-2026-001",
                "containerNumbers": ["ABCD1234567"],
                "shipper": "Example Export Company",
                "consignee": "Example Import Company",
                "packageCount": "120",
                "grossWeight": "1,250 KGS",
                "netWeight": "1,100 KGS",
                "volume": "12.5 CBM",
            },
            "fullText": "BILL OF LADING",
            "reviewRequired": True,
            "engine": "PaddleOCR",
        }
        result = OcrResponse.model_validate(payload)
        self.assertEqual("BillOfLading", result.documentType)
        self.assertEqual("ABCD1234567", result.extractedFields.containerNumbers[0])

    def test_response_schema_rejects_invalid_document_type_and_page_count(self):
        payload = {
            "fileName": "invalid.pdf",
            "documentType": "UnknownDocumentType",
            "documentTypeConfidence": 0.5,
            "pageCount": 16,
            "extractedFields": {},
            "fullText": "text",
            "reviewRequired": True,
            "engine": "PaddleOCR",
        }
        with self.assertRaises(Exception):
            OcrResponse.model_validate(payload)

    def test_extracted_fields_schema_rejects_non_string_container_values(self):
        with self.assertRaises(Exception):
            ExtractedFields.model_validate({"containerNumbers": [1234567]})


    def test_ai_extraction_schema_accepts_confidence_and_nullable_fields(self):
        extraction = AIExtraction.model_validate({
            "documentType": "BillOfLading",
            "documentTypeConfidence": 0.91,
            "extractedFields": {
                "billOfLadingNumber": "BL-001",
                "containerNumbers": ["ABCD1234567"],
                "shipper": None,
                "consignee": "Importer Ltd",
                "packageCount": None,
                "grossWeight": "2,000 KGS",
                "netWeight": None,
                "volume": None,
            },
            "confidenceByField": {"billOfLadingNumber": 0.98, "consignee": 0.82},
        })
        self.assertEqual("BL-001", extraction.extractedFields.billOfLadingNumber)
        self.assertEqual(0.98, extraction.confidenceByField["billOfLadingNumber"])

    def test_local_fallback_is_available_without_openai_key(self):
        extraction = local_extraction(
            "Unknown", 0.0,
            {"billOfLadingNumber": None, "containerNumbers": [], "shipper": None,
             "consignee": None, "packageCount": None, "grossWeight": None,
             "netWeight": None, "volume": None},
        )
        self.assertEqual("Unknown", extraction.documentType)
        with patch.dict(os.environ, {"OPENAI_API_KEY": ""}):
            self.assertFalse(openai_is_configured())

    def test_ai_schema_rejects_out_of_range_confidence(self):
        with self.assertRaises(Exception):
            AIExtraction.model_validate({
                "documentType": "Unknown",
                "documentTypeConfidence": 1.5,
                "extractedFields": {},
                "confidenceByField": {},
            })

    def test_openai_json_schema_is_strict_and_requires_all_fields(self):
        schema = _strict_response_schema()
        self.assertFalse(schema["additionalProperties"])
        self.assertEqual(set(schema["properties"]), set(schema["required"]))
        extracted = schema["properties"]["extractedFields"]
        self.assertFalse(extracted["additionalProperties"])
        self.assertEqual(set(extracted["properties"]), set(extracted["required"]))
        self.assertEqual(["string", "null"], extracted["properties"]["shipper"]["type"])
        confidence = schema["properties"]["confidenceByField"]
        self.assertEqual(set(confidence["properties"]), set(confidence["required"]))

    def test_first_returns_none_when_pattern_does_not_match(self):
        self.assertIsNone(first([r"SHIPPER\s*[:\n]+([^\n]+)"], "NO PARTY DATA"))


class OcrProviderFallbackTests(unittest.IsolatedAsyncioTestCase):
    def setUp(self):
        self.fields = {
            "billOfLadingNumber": "BL-LOCAL",
            "containerNumbers": ["ABCD1234567"],
            "shipper": None,
            "consignee": None,
            "packageCount": None,
            "grossWeight": None,
            "netWeight": None,
            "volume": None,
        }

    async def test_missing_key_uses_rules_without_calling_openai(self):
        with patch("ocr_ai.openai_is_configured", return_value=False), patch(
            "ocr_ai.extract_with_openai", new_callable=AsyncMock
        ) as openai_call:
            result, provider, model, warnings = await extract_with_fallback(
                "BILL OF LADING", "BillOfLading", 0.8, self.fields
            )

        self.assertEqual("rules", provider)
        self.assertIsNone(model)
        self.assertEqual([], warnings)
        self.assertEqual("BL-LOCAL", result.extractedFields.billOfLadingNumber)
        openai_call.assert_not_awaited()

    async def test_openai_timeout_preserves_rule_result_and_safe_warning(self):
        with patch("ocr_ai.openai_is_configured", return_value=True), patch(
            "ocr_ai.extract_with_openai",
            new_callable=AsyncMock,
            side_effect=TimeoutError("secret request detail must not leak"),
        ):
            result, provider, model, warnings = await extract_with_fallback(
                "BILL OF LADING", "BillOfLading", 0.8, self.fields
            )

        self.assertEqual("rules", provider)
        self.assertIsNone(model)
        self.assertEqual("BL-LOCAL", result.extractedFields.billOfLadingNumber)
        self.assertEqual(1, len(warnings))
        self.assertIn("TimeoutError", warnings[0])
        self.assertNotIn("secret request detail", warnings[0])

    async def test_openai_success_returns_validated_ai_extraction(self):
        ai_result = local_extraction(
            "BillOfLading", 0.97,
            {**self.fields, "billOfLadingNumber": "BL-AI"},
        )
        with patch("ocr_ai.openai_is_configured", return_value=True), patch(
            "ocr_ai.extract_with_openai",
            new_callable=AsyncMock,
            return_value=(ai_result, "gpt-4.1-mini"),
        ):
            result, provider, model, warnings = await extract_with_fallback(
                "BILL OF LADING", "BillOfLading", 0.8, self.fields
            )

        self.assertEqual("openai", provider)
        self.assertEqual("gpt-4.1-mini", model)
        self.assertEqual([], warnings)
        self.assertEqual("BL-AI", result.extractedFields.billOfLadingNumber)


if __name__ == "__main__":
    unittest.main()
