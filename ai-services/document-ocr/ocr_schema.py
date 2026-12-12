from typing import Literal

from pydantic import BaseModel, ConfigDict, Field


DocumentType = Literal[
    "BillOfLading",
    "PackingList",
    "CargoManifest",
    "CommercialInvoice",
    "Unknown",
]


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


class AIExtraction(BaseModel):
    model_config = ConfigDict(extra="forbid")

    documentType: DocumentType
    documentTypeConfidence: float = Field(ge=0, le=1)
    extractedFields: ExtractedFields
    confidenceByField: dict[str, float | None] = Field(default_factory=dict)


class OcrResponse(BaseModel):
    model_config = ConfigDict(extra="forbid")

    fileName: str = Field(min_length=1)
    documentType: DocumentType
    documentTypeConfidence: float = Field(ge=0, le=1)
    pageCount: int = Field(ge=1, le=15)
    extractedFields: ExtractedFields
    fullText: str = Field(max_length=50000)
    fullTextTruncated: bool = False
    reviewRequired: Literal[True]
    engine: Literal["PaddleOCR"]
    extractionProvider: Literal["rules", "openai"] = "rules"
    extractionModel: str | None = None
    confidenceByField: dict[str, float | None] = Field(default_factory=dict)
    warnings: list[str] = Field(default_factory=list)
