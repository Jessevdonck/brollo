import json
import shutil
import tempfile
from pathlib import Path

import onnx
import sentencepiece
import torch
from huggingface_hub import hf_hub_download
from onnxruntime.quantization import QuantType, quantize_dynamic
from transformers import MarianMTModel

MODEL = "Helsinki-NLP/opus-mt-nl-en"
# The main version only has a file format that can run code. This one has the same weights as safetensors.
REVISION = "aba87d1c1a6e4be1563fd04c819f27c70f442ebf"

ROOT = Path(__file__).resolve().parents[2]
TARGET = ROOT / "models" / "translation-nl-en"
REFERENCE = ROOT / "tests" / "reference" / "translation.json"

TOKENIZER_CASES = [
    "wandelen in het bos",
    "straat met auto's",
    "skiën",
    "  twee  spaties ",
    "Café in Zürich, €12,50 (2024-07-01)",
    "een skiër die van een helling afdaalt",
]


class Encoder(torch.nn.Module):
    def __init__(self, model):
        super().__init__()
        self.encoder = model.model.encoder

    def forward(self, input_ids):
        return self.encoder(input_ids=input_ids).last_hidden_state


class Decoder(torch.nn.Module):
    def __init__(self, model):
        super().__init__()
        self.decoder = model.model.decoder
        self.pad_id = model.config.pad_token_id
        self.register_buffer("weight", model.lm_head.weight.detach().clone())
        self.register_buffer("bias", model.final_logits_bias.clone())

    def forward(self, output_ids, encoded):
        hidden = self.decoder(
            input_ids=output_ids, encoder_hidden_states=encoded, use_cache=False
        ).last_hidden_state[:, -1]
        # The padding token is the last one and never a good answer.
        return (hidden @ self.weight.T + self.bias)[:, : self.pad_id].argmax(-1)


def export(module, example, input_names, output_name, shapes, path: Path, metadata=None) -> None:
    with tempfile.TemporaryDirectory() as folder:
        full = Path(folder) / path.name
        torch.onnx.export(
            module.eval(),
            example,
            full,
            input_names=input_names,
            output_names=[output_name],
            dynamic_shapes=shapes,
            external_data=False,
            dynamo=True,
        )
        # Signed weights can overflow on processors without VNNI.
        quantize_dynamic(full, path, weight_type=QuantType.QUInt8)
    if metadata:
        model = onnx.load(path)
        onnx.helper.set_model_props(model, metadata)
        onnx.save(model, path)
    print(f"{path.name}: {path.stat().st_size / 1e6:.0f} MB")


def main() -> None:
    model = MarianMTModel.from_pretrained(
        MODEL, revision=REVISION, use_safetensors=True, attn_implementation="eager"
    ).eval()
    pad_id = model.config.pad_token_id
    assert pad_id == model.config.vocab_size - 1 and model.config.eos_token_id == 0

    TARGET.mkdir(parents=True, exist_ok=True)
    for file in ("source.spm", "vocab.json"):
        shutil.copyfile(hf_hub_download(MODEL, file, revision=REVISION), TARGET / file)

    source = torch.tensor([[10, 20, 30, 0]])
    encoder = Encoder(model)
    with torch.inference_mode():
        encoded = encoder(source)
    length, output_length = torch.export.Dim("length"), torch.export.Dim("output_length")
    export(encoder, (source,), ["input_ids"], "encoded", ({1: length},), TARGET / "encoder.onnx")
    export(
        Decoder(model),
        (torch.tensor([[pad_id, 5, 6]]), encoded),
        ["output_ids", "encoded"],
        "next_id",
        ({1: output_length}, {1: length}),
        TARGET / "decoder.onnx",
        {"start_id": str(model.config.decoder_start_token_id)},
    )

    tokenizer = sentencepiece.SentencePieceProcessor(model_file=str(TARGET / "source.spm"))
    vocabulary = json.loads((TARGET / "vocab.json").read_text(encoding="utf-8"))
    reference = [
        {
            "text": text,
            "tokens": [
                *(vocabulary.get(piece, vocabulary["<unk>"]) for piece in tokenizer.encode(text, out_type=str)),
                0,
            ],
        }
        for text in TOKENIZER_CASES
    ]
    REFERENCE.write_text(json.dumps(reference, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
