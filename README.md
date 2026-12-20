# MIG.Audio

Local speech recognition and synthesis interfaces for [MIG](https://github.com/genielabs/mig-service-dotnet), intended for HomeGenie and other MIG clients.

Requires .NET 10. Recognition uses Whisper.net; synthesis uses Piper VITS via sherpa-onnx. Models run on the host; microphone recording and audio playback belong to the client.

## Changes in 1.1.0

- Whisper now defaults to one fewer thread than the logical processors available to .NET, with a minimum of 1 and a maximum of 6. A four-core host defaults to 3 threads. Existing positive settings, including values above 6, are preserved.

- Updated Whisper.net and its runtimes to 1.9.6 and sherpa-onnx to 2.0.4.
- Piper Phonemize 1.6.1 now converts text into phonemes before synthesis. The first voice initializes eSpeak NG from its installed data. Calls to the shared phonemizer are serialized. Voice commands, speaker selection and playback speed are unchanged.
- MIG.Audio is now licensed under AGPL-3.0-or-later. The MIG core retains its Apache-2.0 license.

## Changes in 1.0.2

- Release native speech buffers on the synthesis thread before unlocking the engine. Each request copies the samples once.
- Fix a native crash reproduced on Raspberry Pi OS Bullseye (ARM64, glibc 2.31). No system library upgrade is required.
- Keep isolated loading on newer glibc systems. The HTTP API and voice settings are unchanged.

## HTTP API

Transcription and synthesis examples use HTTP POST; model-service examples use GET. Path parameters are positional; omitted values or the literal `default` use the interface configuration. Overrides apply only to the current request.

| Domain / command | Parameters after command | POST body | Result |
| --- | --- | --- | --- |
| `Audio.VoiceRecognizer/{address}/Voice.Transcribe` | `language/model` | WAV or raw PCM | MIG `ResponseText` (`ResponseValue`) |
| `Audio.VoiceSynthesizer/{address}/Voice.Synthesize` | `speed/voice/speaker` | UTF-8 text | Binary WAV |

`Voice.Speak` is an alias of `Voice.Synthesize`, with the same positional parameters and POST text body. The former GET URL containing the text as the first option is no longer supported.

Examples:

```sh
curl --data-binary @recording.wav -H 'Content-Type: application/octet-stream' \
  http://localhost:8088/api/Audio.VoiceRecognizer/chat-1/Voice.Transcribe/it/base

curl --data-binary 'Ciao, questa è una prova.' -H 'Content-Type: text/plain; charset=utf-8' \
  http://localhost:8088/api/Audio.VoiceSynthesizer/chat-1/Voice.Synthesize/1.15/it_IT-paola-medium/0 \
  --output response.wav
```

Recognition input must be PCM mono, 16 kHz, 16-bit signed samples, little endian, either raw or inside a WAV container. Compressed browser recording formats are not accepted. Model identifiers can be `base` or `ggml-base.bin`; arbitrary filesystem paths are rejected. Synthesis speed must be finite and positive, using a decimal point. The speaker must exist in the selected voice.

MIG errors return a JSON `ResponseStatus`, potentially with HTTP 200 according to gateway behavior. Clients requesting a WAV must distinguish JSON errors from binary success. The current MIG gateway does not explicitly set an audio MIME type for an interface's binary result; browser clients can create an `audio/wav` Blob.

### Request parameters

Every URL starts with `/api/`. `{address}` identifies the chat/module receiving events; it is not a model identifier. Use `0` for a single channel, or a distinct address such as `chat-1` for each conversation. The reserved `service` address is for model management.

| Interface | Position | Parameter | Default | Accepted values |
| --- | --- | --- | --- | --- |
| Recognizer | 1 | `language` | configured `Language` (`auto`) | Whisper language code such as `it`, `en`, `fr`, or `auto` for detection |
| Recognizer | 2 | `model` | configured `ModelName` (`ggml-base.bin`) | Model identifier, such as `base`, `base.en`, or `ggml-base.bin` |
| Synthesizer | 1 | `speed` | configured `Speed` (`1.0`) | Finite positive number; `1.15` is faster and `0.85` is slower |
| Synthesizer | 2 | `voice` | configured `Voice` (`it_IT-paola-medium`) | Installed or downloadable Piper voice identifier |
| Synthesizer | 3 | `speaker` | `0` | Non-negative speaker index supported by the selected voice |

Use `default` to leave an earlier position unchanged while overriding a later one. English-only recognition models (`.en`) should be used with English. Threads and acceleration are interface options, not per-request URL parameters.

```sh
# Use all configured defaults.
curl --data-binary @recording.wav -H 'Content-Type: audio/wav' \
  http://localhost:8088/api/Audio.VoiceRecognizer/chat-1/Voice.Transcribe

# Keep the configured language, but select the small recognition model.
curl --data-binary @recording.wav -H 'Content-Type: audio/wav' \
  http://localhost:8088/api/Audio.VoiceRecognizer/chat-1/Voice.Transcribe/default/small

# Change only speed; text is always the POST body.
curl --data-binary 'Questa voce viene generata sul server.' \
  -H 'Content-Type: text/plain; charset=utf-8' \
  http://localhost:8088/api/Audio.VoiceSynthesizer/chat-1/Voice.Speak/0.85 \
  --output response.wav

# Keep speed unchanged and choose a voice.
curl --data-binary 'Ciao!' -H 'Content-Type: text/plain; charset=utf-8' \
  http://localhost:8088/api/Audio.VoiceSynthesizer/chat-2/Voice.Synthesize/default/it_IT-paola-medium \
  --output response.wav
```

### Default-setting commands

| Command | Value | Result |
| --- | --- | --- |
| `/api/Audio.VoiceRecognizer/0/Voice.SetLanguage/it` | First path parameter or UTF-8 POST body | MIG `ResponseStatus` |
| `/api/Audio.VoiceSynthesizer/0/Voice.SetSpeed/1.15` | First path parameter or UTF-8 POST body | MIG `ResponseStatus` |

These commands change the running interface defaults; they do not select a separate engine for each address. Use the host application's interface configuration API to persist options across restarts.

## Channels and events

Only `0` (the engine) and `service` (model preparation/status) are exposed by `GetModules()`. Request addresses such as `chat-1` or `ui-...` remain accepted as event routing identifiers, but never create discoverable modules. There is no dynamic channel registry, idle timer or module-change notification for request addresses.

HTTP responses and event domain/address/property payloads are unchanged: transcription returns text and synthesis returns WAV audio. Engine readiness/errors still use `0`; model/download events still use `service`; request-result events retain the caller's address.

Compatibility: HomeGenie's current automation routing requires an existing module. Events for unregistered request addresses are still emitted by MIG.Audio but do not update HG module properties or trigger its module automations. Use address `0` when persistent engine-module events are required. YoT chat/widget speech and chat recognition consume the HTTP response directly and do not require request-address modules.

Rolling back requires reinstalling the previous MIG.Audio package/assembly; do not rewrite user groups or module configuration. HomeGenie's `modulesGarbage` behavior is unchanged and tracked separately.

Engines are shared across addresses. Requests are serialized per interface, including model selection and event emission; recognition and synthesis use separate engines. The currently loaded model/voice is reused until a different one is requested. Defaults are never changed by an override.

Recognition publishes `Voice.Duration`, `Voice.Language`, `Voice.Model`, `Voice.Text`, then `Voice.Recognized` (inference seconds). Synthesis publishes `Voice.Text`, `Voice.Duration`, `Voice.Speed`, `Voice.Voice`, then `Voice.Synthesized` (generation seconds). Events are emitted synchronously in this order by MIG.Audio. Downstream consumers can schedule their own asynchronous processing.

Engine readiness/errors use module `0`; request results use the requested address. Duration and timing events use invariant decimal formatting. No request correlation ID, streaming inference or cancellation command is implemented yet.

## Interface configuration

| Domain | Option | Default | Purpose |
| --- | --- | --- | --- |
| `Audio.VoiceRecognizer` | `ModelName` | `ggml-base.bin` | Default recognition model |
| `Audio.VoiceRecognizer` | `Language` | `auto` | Default language or automatic detection |
| `Audio.VoiceRecognizer` | `Threads` | `clamp(ProcessorCount - 1, 1, 6)` | Positive processing thread count |
| `Audio.VoiceRecognizer` | `Acceleration` | `cpu` | `cpu` or `gpu`; changing mode requires a host restart |
| `Audio.VoiceSynthesizer` | `Voice` | `it_IT-paola-medium` | Default Piper voice |
| `Audio.VoiceSynthesizer` | `Speed` | `1.0` | Default positive synthesis speed |
| `Audio.VoiceSynthesizer` | `Threads` | `2` | Positive processing thread count |

Register both domains with `AssemblyName="MIG.Audio.dll"` in the MIG host configuration. Enable each interface independently; disabled interfaces do not initialize their engine.

`Voice.SetLanguage` and `Voice.SetSpeed` change defaults explicitly, accepting a UTF-8 POST body or their first path option. Disabled interfaces reject requests. Whisper runtime selection is process-wide: changing CPU/GPU mode after initialization requires a process restart. CPU is the tested baseline; GPU requests may fall back to CPU if engine initialization fails. GPU runtime variants need separate validation on suitable hardware.

## Models

Recognition models reside under `<AppBase>/data/models/asr/`. Missing tiny, base, small and medium models (including `.en`) are downloaded automatically. Downloads are written to a temporary file before replacing the final file. Other model names require an installed file.

Piper voices must be installed under `<AppBase>/data/models/tts/vits-piper-<voice>/` or `<AppBase>/data/models/tts/<voice>/`. Each voice requires `<voice>.onnx`, `tokens.txt`, and the voice's `espeak-ng-data` directory. Use sherpa-onnx-compatible Piper bundles. Missing voices are downloaded automatically from the official sherpa-onnx `tts-models` release, extracted into a staging directory, and installed only after validating the model, tokens and espeak data. Existing compatible installations are reused.

## Build and testing

```sh
dotnet build MIG.Audio.sln -c Release
dotnet test MIG.Audio.Tests/MIG.Audio.Tests.csproj -c Release
dotnet run --project Test.WebService -c Release -- --port=18088 --self-test
dotnet run --project Test.WebService -c Release -- --port=18088 --native-test
```

`--self-test` checks HTTP validation without loading models. `--native-test` additionally requires installed `ggml-base.bin` and `it_IT-paola-medium`, synthesizes audio, resamples it to 16 kHz, transcribes it, and checks separate channels, event order and concurrent synthesis. Generated WAVs are saved beside the test host binaries.

The host loads engines on demand and listens on localhost by default. Use `--host=<hostname>` to choose a different binding; Windows HttpListener may require an appropriate URL reservation. No system permissions are changed by the host. Stop with Ctrl+C.

## Publishing

GitHub Actions (`.github/workflows/publish.yml`) builds, runs unit and HTTP tests, and packs on pushes to main and version tags. Only tags of the form `v<version>` publish to NuGet.org and create a GitHub release. For example, `v1.0.0-preview.3` publishes a preview and marks the GitHub release as a prerelease. Untagged builds produce downloadable artifacts only.

NuGet publishing uses `NuGet/login@v1` and GitHub OIDC, without a stored API key. Configure a NuGet trusted publishing policy for repository owner `genielabs`, repository `mig-audio`, workflow file `publish.yml` (file name only), no environment, push-new-packages-and-versions scope, and package pattern `MIG.Audio`. The workflow uses NuGet profile `G-Labs`. GitHub releases use the workflow's temporary `GITHUB_TOKEN`. Re-running a tag build skips package versions already uploaded and retries symbol/release uploads.

AppVeyor remains an independent build, test and packaging check; its deployments are disabled. No long-lived publishing credentials are needed in either CI configuration.

Native runtime assets must be verified in restore/publish output for each supported RID. CUDA/Vulkan packaging is not validated by the default CPU build.

## References

- [HomeGenie](https://github.com/genielabs/HomeGenie)
- [Whisper.net](https://github.com/nikstra/whisper.net)
- [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx)

## Model management

### Model service events

Each audio interface exposes a `service` module, separate from chat addresses. Model preparation emits `Download.Model`, `Download.State` (`Idle`, `Downloading`, `Extracting`, `Completed`, `Error`), `Download.Progress` (0–100, or -1 for unknown length), `Download.Bytes`, `Download.TotalBytes` and `Download.Error`. `Voice.Status` on this module reports `Loading`, `Ready`, `Error` or `Disconnected`; download completion does not imply engine readiness. Downloads are automatic when the interface connects or a requested model is first used. Failed downloads never replace an installed model.

### Model download controls

Enabling an interface starts model preparation in the background and returns immediately. Disabling cancels preparation and retains partial downloads. Service commands use `/api/<domain>/service/`:

- `Models.List`: known model identifiers (Whisper models or Piper voices from the official sherpa-onnx catalog).
- `Model.Status`: selected model, full file path, installed flag, file and partial download sizes, readiness and last service events.
- `Download.Stop`: pause preparation, retaining downloaded data.
- `Download.Resume`: resume preparation, using HTTP Range and If-Range validators where supported; otherwise restart the transfer safely.
- `Download.Restart`: download again from the beginning, replacing the installed model only after the new download has completed and been validated.
- `Model.Load`: prepare the configured model after an option change.

Example service requests (replace the domain with `Audio.VoiceSynthesizer` for voices):

```sh
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Models.List
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Model.Status
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Download.Stop
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Download.Resume
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Download.Restart
curl http://localhost:8088/api/Audio.VoiceRecognizer/service/Model.Load
```

Status and catalog queries return JSON objects/arrays; preparation controls return MIG `ResponseStatus`. `Download.Stop` remains available when disabled; Resume, Restart and Model.Load require an enabled interface. Service commands do not take a text or audio payload.

Download states also include `Stopping` and `Paused`. Cancelling extraction preserves the completed archive so it can be extracted again. Paused downloads do not resume until the interface is enabled again or Resume is requested. All controls and status queries remain responsive during preparation.

### Native ONNX runtime coexistence

On Linux, MIG.Audio uses an isolated loader namespace when glibc exports `dlmopen` from libc. On older glibc systems with a separate libdl (including Raspberry Pi OS Bullseye), it loads Sherpa in the host namespace to avoid crashes during symbol resolution. In this mode MIG.Audio checks the resolved ONNX API before creating the engine. If Sherpa resolves an incompatible ONNX library, synthesis stops with an explicit error. The Linux ARM64 builds of HomeGenie ONNX 1.23.2 and Sherpa ONNX have distinct SONAMEs and can coexist. The package copies these libraries to `runtimes/mig-audio/<rid>/native`, separate from the host application's ONNX runtime. Keep that directory when deploying or publishing. A native load failure is reported before creating the Sherpa TTS object, avoiding the upstream finalizer crash on missing libraries. Linux requires glibc; musl is not supported by this loader.

Native lifecycle regression test (Linux with isolated loading and HomeGenie's ONNX version):

```sh
OMP_WAIT_POLICY=PASSIVE dotnet run --project Test.WebService -c Release -p:TestHostOnnxConflict=true -- \
  --native-lifecycle-test \
  --onnx-runtime="$PWD/Test.WebService/bin/Release/net10.0/runtimes/host-onnx/linux-x64/native/libonnxruntime.so"
```

This runs an ONNX 1.23.2 identity model before and after five enable/synthesize/disable cycles on separate threads. Run the same command without the `--onnx-runtime` argument in a fresh process to test speech first. On ARM64, replace `linux-x64` with `linux-arm64`. The isolated glibc locale tables are initialized on each calling thread before creating, using or disposing Sherpa objects (glibc bug 32483).

For a voice switching test, install the `it_IT-paola-medium` and `en_GB-alba-medium` Piper models under `data/models/tts` in the test output directory. This explicit test checks five WAV responses, switches voices twice and forces garbage collection after each synthesis and after disconnect.

```sh
dotnet test MIG.Audio.Tests -c Release --filter FullyQualifiedName=MIG.Audio.Tests.VoiceLifecycleTests.RepeatedSynthesisSurvivesCollectionAndVoiceChanges
```

## Browser integration

Capture microphone audio in the client, convert it to mono 16 kHz PCM16 WAV, and POST it to `Voice.Transcribe`. Read the recognized text from `ResponseValue` and let the user review it before sending a chat message. Browser microphone access requires HTTPS or localhost; an ordinary HTTP LAN address cannot grant microphone access.

POST the assistant's text to `Voice.Synthesize`, check for JSON errors, and play the returned WAV on the client. This interface generates audio; it does not play it through the server's speakers. Recognition and synthesis can be combined with either local or cloud language models.

## License

MIG.Audio is licensed under AGPL-3.0-or-later starting with 1.1.0-preview.1. Version 1.0.2 was released under Apache-2.0. See LICENSE and NOTICE for details. Models and dependencies retain their own licenses.
