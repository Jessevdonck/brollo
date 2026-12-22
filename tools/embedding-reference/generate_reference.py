import argparse
import json
import shutil
from pathlib import Path

import numpy as np
import onnx
import torch
from huggingface_hub import hf_hub_download
from PIL import Image, ImageOps
from tokenizers import Tokenizer
from transformers import AutoModel
from transformers.models.siglip.image_processing_pil_siglip import SiglipImageProcessorPil

MODEL = "google/siglip2-base-patch16-224"
REVISION = "75de2d55ec2d0b4efc50b3e9ad70dba96a7b2fa2"
TEXT_LENGTH = 64
PAD_ID = 0
EOS_ID = 1

ROOT = Path(__file__).resolve().parents[2]
REFERENCE = ROOT / "tests" / "reference"
MODELS = ROOT / "models" / "siglip2-base-patch16-224"

QUERIES = {
    "a path through the forest": "forest.jpg",
    "waves on a sandy beach": "beach.jpg",
    "a dog behind a fence": "dog.jpg",
    "a bicycle": "bicycle.jpg",
    "Pizza Margherita": "pizza.jpg",
    "city skyline at night": "city-night.jpg",
    "a small boat": "boat.jpg",
    "a bee on a sunflower": "sunflower.jpg",
    "een portret van een kat": "cat.jpg",
    "an old train": "train.jpg",
}

TOKENIZER_CASES = [
    "",
    " ",
    "HIKING in the Forest!",
    "  two  leading and   repeated spaces ",
    "line one\nline two\ttabbed",
    "Café in Zürich, €12.50 (2024-07-01)",
    "富士山の日の出",
    "собака на пляже",
    "🏔️ sunrise 👨‍👩‍👧",
    "rare characters: \U00013000 \u1680",
    "a very long description " * 20,
]


class ImageEncoder(torch.nn.Module):
    def __init__(self, model):
        super().__init__()
        self.model = model.vision_model

    def forward(self, pixel_values):
        pooled = self.model(pixel_values=pixel_values).pooler_output
        return torch.nn.functional.normalize(pooled, dim=-1)


class TextEncoder(torch.nn.Module):
    def __init__(self, model):
        super().__init__()
        self.model = model.text_model

    def forward(self, input_ids):
        pooled = self.model(input_ids=input_ids).pooler_output
        return torch.nn.functional.normalize(pooled, dim=-1)


def tokenize(tokenizer: Tokenizer, text: str) -> list[int]:
    # Not via transformers: its lowercasing and padding differ between versions.
    ids = tokenizer.encode(text.lower(), add_special_tokens=False).ids
    ids = ids[: TEXT_LENGTH - 1] + [EOS_ID]
    return ids + [PAD_ID] * (TEXT_LENGTH - len(ids))


def prepare(processor, path: Path) -> tuple[np.ndarray, np.ndarray]:
    with Image.open(path) as image:
        rgb = ImageOps.exif_transpose(image).convert("RGB")
    values = processor(rgb, return_tensors="np")["pixel_values"][0]
    pixels = np.rint((values.transpose(1, 2, 0) + 1) * 127.5).astype(np.uint8)
    np.testing.assert_allclose(pixels / 127.5 - 1, values.transpose(1, 2, 0), atol=1e-6)
    return pixels, values


def allow_inferred_shapes(path: Path) -> None:
    # The exporter sets "allowzero" next to a -1 in the shape. The two can't be combined,
    # and DirectML refuses to run such a model. No shape contains a zero, so it is not needed.
    model = onnx.load(path)
    for node in model.graph.node:
        for attribute in node.attribute:
            if node.op_type == "Reshape" and attribute.name == "allowzero":
                attribute.i = 0
    onnx.save(model, path)


def export(module, example, input_name: str, path: Path) -> None:
    torch.onnx.export(
        module,
        (example,),
        path,
        input_names=[input_name],
        output_names=["unit_embedding"],
        dynamic_shapes=({0: torch.export.Dim("batch")},),
        external_data=False,
        dynamo=True,
    )
    allow_inferred_shapes(path)
    print(f"{path.name}: {path.stat().st_size / 1e6:.0f} MB")


def write_reference(photos, prepared, texts, tokens, image_embeddings, text_embeddings) -> None:
    (REFERENCE / "pixels").mkdir(exist_ok=True)
    for path, (pixels, _) in zip(photos, prepared):
        Image.fromarray(pixels).save(REFERENCE / "pixels" / f"{path.stem}.png")

    def rounded(vector):
        return [float(f"{value:.7g}") for value in vector]

    reference = {
        "model": MODEL,
        "revision": REVISION,
        "photos": [
            {"file": path.name, "embedding": rounded(vector)}
            for path, vector in zip(photos, image_embeddings)
        ],
        "texts": [
            {"text": text, "bestMatch": QUERIES.get(text), "tokens": ids, "embedding": rounded(vector)}
            for text, ids, vector in zip(texts, tokens, text_embeddings)
        ],
    }
    (REFERENCE / "reference.json").write_text(
        json.dumps(reference, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n"
    )


def main() -> None:
    parser = argparse.ArgumentParser()
    choice = parser.add_mutually_exclusive_group()
    choice.add_argument("--skip-export", action="store_true")
    choice.add_argument("--models-only", action="store_true")
    args = parser.parse_args()

    model = AutoModel.from_pretrained(MODEL, revision=REVISION, dtype=torch.float32).eval()
    processor = SiglipImageProcessorPil.from_pretrained(MODEL, revision=REVISION)
    tokenizer = Tokenizer.from_file(hf_hub_download(MODEL, "tokenizer.json", revision=REVISION))
    tokenizer.no_padding()
    tokenizer.no_truncation()

    photos = sorted((REFERENCE / "images").glob("*.jpg"))
    prepared = [prepare(processor, path) for path in photos]
    texts = [*QUERIES, *TOKENIZER_CASES]
    tokens = [tokenize(tokenizer, text) for text in texts]

    pixel_values = torch.from_numpy(np.stack([values for _, values in prepared]))
    input_ids = torch.tensor(tokens, dtype=torch.int64)
    image_encoder, text_encoder = ImageEncoder(model).eval(), TextEncoder(model).eval()
    with torch.inference_mode():
        image_embeddings = image_encoder(pixel_values).numpy()
        text_embeddings = text_encoder(input_ids).numpy()

    names = [path.name for path in photos]
    scores = text_embeddings @ image_embeddings.T
    for row, (query, expected) in enumerate(QUERIES.items()):
        best = names[int(scores[row].argmax())]
        print(f"{query!r}: {best} ({scores[row].max():.3f})")
        assert best.replace("-rotated", "") == expected, f"expected {expected}"

    if not args.models_only:
        write_reference(photos, prepared, texts, tokens, image_embeddings, text_embeddings)

    if args.skip_export:
        return
    MODELS.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(
        hf_hub_download(MODEL, "tokenizer.model", revision=REVISION), MODELS / "tokenizer.model"
    )
    export(image_encoder, pixel_values[:2], "pixel_values", MODELS / "image-encoder.onnx")
    export(text_encoder, input_ids[:2], "input_ids", MODELS / "text-encoder.onnx")


if __name__ == "__main__":
    main()
