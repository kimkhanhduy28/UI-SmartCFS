import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from ocr_helpers import detect_type, extract_fields, first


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

    def test_first_returns_none_when_pattern_does_not_match(self):
        self.assertIsNone(first([r"SHIPPER\s*[:\n]+([^\n]+)"], "NO PARTY DATA"))


if __name__ == "__main__":
    unittest.main()
