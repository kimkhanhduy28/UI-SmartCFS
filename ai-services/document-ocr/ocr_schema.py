from typing import Literal

from pydantic import BaseModel, ConfigDict, Field


class ExtractedFields(BaseModel):
    model_config = ConfigDict(extra="forbid")

    billOfLadingNumber: str | None = None
    containerNumbers: list[str] = Field(default_factory=list)
    shipper: str | None = None
    consignee: str | None = None
    packageCount: str | None = None
    grossWeight: str | None = None
    netWeight: str | None = None
    volume: str | None = None


class OcrResponse(BaseModel):
    model_config = ConfigDict(extra="forbid")

    fileName: str = Field(min_length=1)
    documentType: Literal[
        "BillOfLading",
        "PackingList",
        "CargoManifest",
        "CommercialInvoice",
        "Unknown",
    ]
    documentTypeConfidence: float = Field(ge=0, le=1)
    pageCount: int = Field(ge=1, le=15)
    extractedFields: ExtractedFields
    fullText: str = Field(max_length=50000)
    reviewRequired: Literal[True]
    engine: Literal["PaddleOCR"]
