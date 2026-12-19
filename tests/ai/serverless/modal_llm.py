"""A self-hosted open model on a rented serverless GPU, for the draft-quality benchmark (tests/ai).

The app calls it like any other AI machine: Ai:BaseUrl = <the URL modal prints>/v1, Ai:Model = qwen3.6-27b,
Ai:ApiKey = the key stored in the Modal secret. The weights are open (Apache-2.0) and the same files run on a GPU the
organisation buys, so what this measures is what an on-premise install would write.

    uvx modal token new                                                   # once: sign in to Modal
    uvx modal secret create trustcabinet-llm VLLM_API_KEY=<random key>    # once: the bearer key the app sends
    uvx modal deploy tests/ai/serverless/modal_llm.py                     # prints the URL; GPU billed only while up
    uvx modal app stop trustcabinet-llm                                   # when done

The container stops SCALEDOWN_MINUTES after the last request; the first request after that waits for a cold start
(downloading the weights the first time, then loading them from the volume: about 1-3 minutes).
"""
import subprocess

import modal

MODEL = "Qwen/Qwen3.6-27B-FP8"  # 31 GB of FP8 weights: one 48 GB L40S, with room for the cache
SERVED_NAME = "qwen3.6-27b"
VLLM_VERSION = "0.35.0"
GPU = "L40S"
SCALEDOWN_MINUTES = 5
# Long enough for one agenda item of a long meeting in one call, short enough to leave cache for parallel calls.
MAX_MODEL_LEN = 65536

image = (
    modal.Image.from_registry("nvidia/cuda:12.8.1-devel-ubuntu22.04", add_python="3.12")
    .entrypoint([])
    .uv_pip_install(f"vllm=={VLLM_VERSION}", "huggingface_hub[hf_transfer]")
    .env({"HF_HUB_ENABLE_HF_TRANSFER": "1"})
)
weights = modal.Volume.from_name("trustcabinet-hf-cache", create_if_missing=True)
compiled = modal.Volume.from_name("trustcabinet-vllm-cache", create_if_missing=True)

app = modal.App("trustcabinet-llm")


@app.function(
    image=image,
    gpu=GPU,
    scaledown_window=SCALEDOWN_MINUTES * 60,
    max_containers=1,  # never more than one GPU billed at a time, however many calls arrive
    timeout=30 * 60,
    volumes={"/root/.cache/huggingface": weights, "/root/.cache/vllm": compiled},
    secrets=[modal.Secret.from_name("trustcabinet-llm")],  # VLLM_API_KEY: vLLM refuses calls without it
)
@modal.concurrent(max_inputs=8)
@modal.web_server(port=8000, startup_timeout=20 * 60)
def serve():
    subprocess.Popen([
        "vllm", "serve", MODEL,
        "--served-model-name", SERVED_NAME,
        "--host", "0.0.0.0", "--port", "8000",
        "--max-model-len", str(MAX_MODEL_LEN),
        "--kv-cache-dtype", "fp8",
        "--gpu-memory-utilization", "0.92",
        # The app sends no reasoning switch: answer directly, as qwen2.5 does, and keep any thinking out of the answer.
        "--reasoning-parser", "qwen3",
        "--default-chat-template-kwargs", '{"enable_thinking": false}',
        "--uvicorn-log-level", "warning",
    ])
