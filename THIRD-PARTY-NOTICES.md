# Third-party notices

Brollo itself has the [MIT license](LICENSE). It uses the work below, which keeps its own license. Except for the
test files and screenshots, none of it is in this repository: it is downloaded when you build or set up Brollo.

## Models and data

| Name | Used for | License |
| --- | --- | --- |
| [SigLIP 2](https://huggingface.co/google/siglip2-base-patch16-224), Google | Searching photos and videos | [Apache 2.0](licenses/Apache-2.0.txt) |
| [Whisper](https://github.com/openai/whisper), © 2022 OpenAI, converted by [whisper.cpp](https://github.com/ggml-org/whisper.cpp), © 2023-2026 The ggml authors | Speech | [MIT](licenses/whisper.cpp.txt) |
| [BlazeFace](https://storage.googleapis.com/mediapipe-assets/MediaPipe%20BlazeFace%20Model%20Card%20(Full%20Range).pdf), Google | Finding faces | [Apache 2.0](licenses/Apache-2.0.txt) |
| [AuraFace](https://huggingface.co/fal/AuraFace-v1), fal | Comparing faces | [Apache 2.0](licenses/Apache-2.0.txt) |
| [opus-mt-nl-en](https://huggingface.co/Helsinki-NLP/opus-mt-nl-en), Helsinki-NLP | Translating Dutch searches | [Apache 2.0](licenses/Apache-2.0.txt) |
| [Qwen3-VL](https://huggingface.co/Qwen/Qwen3-VL-4B-Instruct), Alibaba Cloud | Describing videos | [Apache 2.0](licenses/Apache-2.0.txt) |
| [GeoNames](https://www.geonames.org) | Names of places | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |

**Changes:** the scripts in `tools/embedding-reference` convert SigLIP 2, BlazeFace and opus-mt-nl-en to ONNX.

## Programs

| Name | Used for | License |
| --- | --- | --- |
| [FFmpeg](https://ffmpeg.org/legal.html) | Reading videos | LGPL 2.1 or later, or GPL, depending on the build. Brollo starts it as a separate program |
| [dav1d](https://code.videolan.org/videolan/dav1d), © 2018-2025 VideoLAN and dav1d authors | Reading AV1 videos, in the FFmpeg of the Mac app | BSD 2-Clause |
| [Ollama](https://github.com/ollama/ollama) | Running Qwen3-VL | MIT |

## Libraries

| Name | License |
| --- | --- |
| [.NET, ASP.NET Core, Microsoft.Data.Sqlite and Microsoft.ML.Tokenizers](https://github.com/dotnet), © Microsoft Corporation | MIT |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime), © Microsoft Corporation | MIT |
| [DirectML](https://www.nuget.org/packages/Microsoft.AI.DirectML), © Microsoft Corporation | [Microsoft license](https://www.nuget.org/packages/Microsoft.AI.DirectML/1.15.4/License), not open source |
| [Visual C++ runtime](https://learn.microsoft.com/cpp/windows/redistributing-visual-cpp-files), © Microsoft Corporation | [Microsoft license](https://learn.microsoft.com/visualstudio/releases/2026/redistribution), not open source. Only in the installer |
| [Magick.NET](https://github.com/dlemstra/Magick.NET), © Dirk Lemstra | [Apache 2.0](licenses/Apache-2.0.txt). Contains ImageMagick and other libraries, some under the LGPL, listed in the `Notice.txt` of the package |
| [Model Context Protocol C# SDK](https://github.com/modelcontextprotocol/csharp-sdk), © Model Context Protocol a Series of LF Projects, LLC | [Apache 2.0](licenses/Apache-2.0.txt) |
| [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw), © 2014-2024 SourceGear, LLC | [Apache 2.0](licenses/Apache-2.0.txt). Contains [SQLite](https://sqlite.org/copyright.html), public domain |
| [Velopack](https://github.com/velopack/velopack), © 2021 Caelan Sayler, © 2024 Velopack Ltd. | [MIT](licenses/Velopack.txt) |
| [Whisper.net](https://github.com/sandrohanea/whisper.net), © 2024 sandrohanea | MIT |
| [Angular](https://github.com/angular/angular), © 2010-2026 Google LLC | MIT |
| [RxJS](https://github.com/ReactiveX/rxjs) | [Apache 2.0](licenses/Apache-2.0.txt) |
| [tslib](https://github.com/microsoft/tslib), © Microsoft Corporation | 0BSD |

Building the page also writes the full license texts of its libraries to `3rdpartylicenses.txt`.

## Test files and screenshots

- [Test photos](tests/reference/images/SOURCES.md), also in the screenshots: CC0
- [Video in the search recording](https://archive.org/details/20240721-174621): CC0
- [Test portraits](tests/reference/faces/SOURCES.md): public domain
- [Test recording](tests/reference/audio/SOURCES.md): public domain
