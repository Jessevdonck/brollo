# Optional features

Brollo works without these. Run the commands in the folder of the project and start Brollo again afterwards. In
Windows PowerShell 5, type `curl.exe` instead of `curl`.

## Speech in videos

Download the model of [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (574 MB, MIT):

```
curl -L --create-dirs -o models/whisper-large-v3-turbo/speech.bin https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-large-v3-turbo-q5_0.bin
```

Its SHA-256 is `394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2`.

## People

Download [AuraFace](https://huggingface.co/fal/AuraFace-v1) (261 MB, Apache 2.0), which compares
them:

```
curl -L --create-dirs -o models/faces/face-encoder.onnx https://huggingface.co/fal/AuraFace-v1/resolve/af6d057c9b0ec4071d4c49c80e3539258798b609/glintr100.onnx
```

Its SHA-256 is `a7933ea5330113b01c9b60351d8f4c33003f145d8470ac5f0e52ee2effe25c60`.

[BlazeFace](https://storage.googleapis.com/mediapipe-assets/MediaPipe%20BlazeFace%20Model%20Card%20(Full%20Range).pdf)
(1 MB, Apache 2.0) finds the faces. This command downloads and converts it:

```
uv run --project tools/embedding-reference tools/embedding-reference/export_face_detector.py
```

## Places

Download the lists of [GeoNames](https://www.geonames.org) (about 10 MB,
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)) and unpack the cities:

```
curl -L --create-dirs -o models/places/cities1000.zip https://download.geonames.org/export/dump/cities1000.zip
curl -L -o models/places/admin1CodesASCII.txt https://download.geonames.org/export/dump/admin1CodesASCII.txt
curl -L -o models/places/countryInfo.txt https://download.geonames.org/export/dump/countryInfo.txt
tar -xf models/places/cities1000.zip -C models/places
```

On Linux, use `unzip -d models/places models/places/cities1000.zip` for the last step.

Brollo compares the position in a photo or video with these lists on your computer, so nobody else sees where you
were. It takes the nearest city within 50 km. Districts of a large city count as that city. You can find a city by its
name in several languages, such as "Gent" or "Ghent", and a region or country by its English name. A photo without a
position gets the place of the photo or video that was made closest in time on the same day, because most cameras have
no GPS but a phone does. `Library:PlacesFolder` chooses another folder, and without the lists only places are left out.

## Search in Dutch

Create the translation model from
[opus-mt-nl-en](https://huggingface.co/Helsinki-NLP/opus-mt-nl-en) (316 MB download, 150 MB on disk, Apache 2.0):

```
uv run --project tools/embedding-reference tools/embedding-reference/export_translator.py
```

The image model understands Dutch less well than English, so Brollo searches for the text you typed and for its
English translation. The translation is made on the CPU of your computer. `Library:TranslationModelFolder` chooses
another folder, and without the model Brollo only searches for the text you typed.

## Descriptions of videos

Install [Ollama](https://ollama.com) (MIT) and download
[Qwen3-VL](https://ollama.com/library/qwen3-vl:4b) (3.3 GB, Apache 2.0):

```
ollama pull qwen3-vl:4b
```

On Windows, Ollama does not have to run already. Brollo starts it when there is a video to describe, and stops it again
when you quit Brollo. An Ollama that already ran keeps running. If you chose another folder for the models in the
settings of Ollama, start Ollama yourself or set `OLLAMA_MODELS` to that folder.

It works best with 6 GB of video memory. With less, Ollama does a part of the work on the CPU, which is slower. A smaller
model for those computers is `qwen3-vl:2b-instruct` (1.9 GB, Apache 2.0). It needs about 3.5 GB of video memory and is
faster, but it makes more mistakes, such as describing a person who is not there. Do not use `qwen3-vl:2b`, which often
thinks too long to give an answer.

`Library:DescriptionModel` chooses another model, and an empty name turns descriptions off. After a change, the next scan
describes all videos again. Brollo refuses an Ollama on another computer and the cloud models of Ollama, so your
videos stay here.
