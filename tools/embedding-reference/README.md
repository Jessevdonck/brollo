# embedding-reference

Runs the original Python version of SigLIP 2 once to produce:

- `models/siglip2-base-patch16-224/`: the ONNX models and tokenizer that the .NET code loads. Not committed (about 1.5 GB).
- `tests/reference/`: tokens, prepared pixels and embeddings that the .NET tests compare against. Committed.

With [uv](https://docs.astral.sh/uv/) installed, run from the repository root:

```
uv run --project tools/embedding-reference tools/embedding-reference/generate_reference.py
```

The first run downloads the 1.5 GB PyTorch model. The app itself does not need Python.

Add `--models-only` to leave the reference values as they are, or `--skip-export` to refresh only those values.

`export_translator.py` does the same for the model that translates Dutch searches. It writes `models/translation-nl-en/`
and `tests/reference/translation.json`.

`export_face_detector.py` converts the model that finds faces, and writes
`models/faces/face-detector-full-range.onnx`.
