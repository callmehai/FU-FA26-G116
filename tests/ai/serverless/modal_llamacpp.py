"""A mixture-of-experts model on a consumer-class GPU with part of it in RAM, for the draft-quality benchmark (tests/ai).

This stands in for the cheapest machine that still runs a model well above qwen2.5 7B: a desktop with a 16 GB card
(RTX 4060 Ti 16 GB) and 32 GB of RAM. Qwen4-35B-A3B is a mixture of experts: 35B parameters, of which only about 3B
work on each token, so the experts that do not fit on the card can wait in RAM and the card still sets the pace.

The L4 rented here is the same generation as a 4060 Ti 16 GB with about the same memory bandwidth (300 vs 288 GB/s),
which is what decides how fast tokens come out. It has 24 GB, so CPU_MOE_LAYERS keeps the experts of that many
layers in RAM until the card holds about what a 16 GB card would; the log prints the card's memory use every minute
to check it. The container gets the cores and RAM of such a desktop.

    uvx modal run tests/ai/serverless/modal_llamacpp.py::download        # once: weights into the volume (CPU only)
    uvx modal deploy tests/ai/serverless/modal_llamacpp.py               # prints the URL; GPU billed only while up
    uvx modal app stop trustcabinet-llm-moe                              # when done

The app calls it like the vLLM one: Ai:BaseUrl = <URL>/v1, Ai:Model = qwen4-35b-a3b, Ai:ApiKey = the key in the
Modal secret trustcabinet-llm.
"""
import os
import subprocess
import threading
import time

import modal

REPO = "unsloth/Qwen4-35B-A3B-GGUF"
QUANT = "UD-Q4_K_XL"  # Unsloth's pick for 32 GB of RAM + VRAM: 24.7 GB of model, plus an 11.5 GB n-gram table on disk
SERVED_NAME = "qwen4-35b-a3b"
LLAMA_CPP_IMAGE = "ghcr.io/ggml-org/llama.cpp:server-cuda12-v1.2.0"  # Qwen4 support landed in ggml-org/llama.cpp#33626
GPU = ["L4", "A10", "L40S"]  # L4 first; on 23/12/2026 Modal had no L4 free for 10 minutes, so A10 or L40S rather than wait
CPU_MOE_LAYERS = 20  # of 40: their experts stay in RAM, so the card holds about 15 GB, as a 16 GB card would
CORES = 8
RAM_MIB = 32 * 1024
CONTEXT = 32768  # one agenda item of a long meeting is cut to 9,000 characters, far below this
SCALEDOWN_MINUTES = 5
MODELS = "/models"
# No Chinese, Japanese or Korean characters, nor their full-width punctuation: at temperature 0 the 35B model still wrote
# "nhóm选用 mô hình" into a Vietnamese draft (23/12/2026). A grammar every answer must match removes those tokens from
# the choice, so they cannot come out at all; a rule in the prompt only makes them rarer.
NO_CJK = r"root ::= [^\u3000-\u303f\u3040-\u30ff\u3400-\u4dbf\u4e00-\u9fff\uac00-\ud7af\uf900-\ufaff\uff00-\uffef]*"

weights = modal.Volume.from_name("trustcabinet-gguf-cache", create_if_missing=True)
app = modal.App("trustcabinet-llm-moe")

downloader = (
    modal.Image.debian_slim(python_version="3.12")
    .uv_pip_install("huggingface_hub[hf_transfer]")
    .env({"HF_HUB_ENABLE_HF_TRANSFER": "1"})
)
server = modal.Image.from_registry(LLAMA_CPP_IMAGE, add_python="3.12").entrypoint([])


@app.function(image=downloader, volumes={MODELS: weights}, timeout=60 * 60)
def download():
    from huggingface_hub import snapshot_download

    snapshot_download(REPO, allow_patterns=[f"{QUANT}/*"], local_dir=f"{MODELS}/{REPO}")
    weights.commit()
    for root, _, files in os.walk(f"{MODELS}/{REPO}"):
        for name in files:
            path = os.path.join(root, name)
            print(path, round(os.path.getsize(path) / 1e9, 2), "GB")


def report_card_memory():
    while True:
        time.sleep(60)
        subprocess.run(["nvidia-smi", "--query-gpu=memory.used,memory.total,utilization.gpu", "--format=csv,noheader"])


@app.function(
    image=server,
    gpu=GPU,
    cpu=CORES,
    memory=RAM_MIB,
    scaledown_window=SCALEDOWN_MINUTES * 60,
    max_containers=1,  # never more than one GPU billed at a time
    timeout=30 * 60,
    volumes={MODELS: weights},
    secrets=[modal.Secret.from_name("trustcabinet-llm")],  # VLLM_API_KEY: the bearer key the app sends
)
@modal.concurrent(max_inputs=8)  # a desktop answers one call at a time (--parallel 1); the rest wait in llama-server
@modal.web_server(port=8000, startup_timeout=20 * 60)
def serve():
    first = f"{MODELS}/{REPO}/{QUANT}/Qwen4-35B-A3B-{QUANT}-00001-of-00002.gguf"
    threading.Thread(target=report_card_memory, daemon=True).start()
    subprocess.Popen([
        "/app/llama-server",
        "--model", first,
        "--alias", SERVED_NAME,
        "--host", "0.0.0.0", "--port", "8000",
        "--api-key", os.environ["VLLM_API_KEY"],
        "--ctx-size", str(CONTEXT),
        "--parallel", "1",
        "--threads", str(CORES),
        "--n-gpu-layers", "99",
        "--n-cpu-moe", str(CPU_MOE_LAYERS),
        # Unsloth's settings: the n-gram table is read from disk on demand rather than held in memory.
        "--load-mode", "mmap", "--lazy-mode", "on", "-ot", "per_layer_token_embd=CPU",
        # The app sends no reasoning switch: answer directly, as qwen2.5 does. Qwen's non-thinking sampling; the app's
        # temperature 0 still wins for the temperature itself.
        "--jinja", "--reasoning", "off",
        "--grammar", NO_CJK,
        "--temp", "0.7", "--top-p", "0.8", "--top-k", "20", "--min-p", "0.0", "--presence-penalty", "1.5",
    ])
