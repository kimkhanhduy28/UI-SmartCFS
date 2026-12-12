import re
from typing import Any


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
