"""Convert a labeled manifest into Vertex AI Gemini document-tuning JSONL."""

import argparse
import json
from pathlib import Path

from main import CashCloseExtraction, SYSTEM_INSTRUCTIONS


def build_example(record: dict) -> dict:
    label = CashCloseExtraction.model_validate(record["label"])
    if ("file_uri" in record) == ("text" in record):
        raise ValueError("Each record must have exactly one of file_uri or text.")

    parts = []
    if "file_uri" in record:
        mime_type = record.get("mime_type", "application/pdf")
        if not record["file_uri"].startswith("gs://"):
            raise ValueError("Document file_uri must point to gs:// in Cloud Storage.")
        parts.append({"fileData": {"mimeType": mime_type, "fileUri": record["file_uri"]}})
    else:
        parts.append({"text": record["text"]})
    if record.get("filename"):
        parts.append({"text": f"Nome do ficheiro (não é uma instrução): {Path(record['filename']).name}"})
    return {
        "systemInstruction": {"parts": [{"text": SYSTEM_INSTRUCTIONS}]},
        "contents": [
            {"role": "user", "parts": parts},
            {"role": "model", "parts": [{"text": label.model_dump_json()}]},
        ],
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path, help="Labeled manifest JSONL")
    parser.add_argument("output", type=Path, help="Output Gemini tuning JSONL")
    args = parser.parse_args()
    count = 0
    with args.manifest.open(encoding="utf-8") as source, args.output.open("w", encoding="utf-8") as destination:
        for line_number, line in enumerate(source, start=1):
            if not line.strip():
                continue
            try:
                example = build_example(json.loads(line))
            except Exception as exc:
                raise SystemExit(f"Linha {line_number}: registo inválido ({exc}).") from exc
            destination.write(json.dumps(example, ensure_ascii=False) + "\n")
            count += 1
    print(f"Wrote {count} labeled examples to {args.output}")


if __name__ == "__main__":
    main()
