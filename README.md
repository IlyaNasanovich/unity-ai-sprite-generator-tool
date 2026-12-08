# Grok Imagine

Editor tool for generating images with xAI `grok-imagine-image-2.0`, with optional local background removal. Requires Unity 6000.2 or newer. Inference Engine (`com.unity.ai.inference` 2.6.1) is pulled in by the package.

## Install

In the Unity project's `Packages/manifest.json`:

```json
"com.stackjack.grok-imagine": "https://github.com/IlyaNasanovich/unity-ai-sprite-generator-tool.git"
```

Open **Tools → Grok Imagine**. The window creates `internal_keys.json` next to the `Assets` folder. Set `grok_token` there. That file stays outside `Assets`, so it is not included in a player build.

## Transparent sprites

Background removal uses [BiRefNet lite](https://huggingface.co/onnx-community/BiRefNet_lite-ONNX) locally at 1024×1024. The weights are not in this repo.

1. Download `onnx/model_fp16.onnx` from that page.
2. Place it at `Assets/GrokImagine/Models/model_fp16.onnx` and let Unity import it as a model asset.
3. On the Generate tab, enable **Remove background**.

Save then writes PNG files with the mask in the alpha channel.

## Example

A fantasy RPG skill icon on the Generate tab, then the same run with the background removed.

![Generate tab with a skill icon prompt template](content/example_1.png)

![Two transparent skill icon previews](content/example_2.png)
