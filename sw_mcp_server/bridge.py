import sys
from typing import Any

import httpx

SW_URL = "http://127.0.0.1:5100"
QUERY_TIMEOUT = 30.0
MODEL_TIMEOUT = 180.0
CAPTURE_TIMEOUT = 60.0


class SolidWorksError(RuntimeError):
    def __init__(self, code: str, message: str, detail: str = "") -> None:
        self.code = code
        self.detail = detail
        super().__init__(format_error(code, message, detail))


def log(message: str) -> None:
    sys.stderr.write(f"[solidworks-bridge] {message}\n")
    sys.stderr.flush()


def format_error(code: str, message: str, detail: str = "") -> str:
    text = f"{code}: {message}"
    if detail:
        text += f" ({detail})"
    return text


def call_sw(
    endpoint: str,
    payload: dict[str, Any] | None = None,
    timeout: float = QUERY_TIMEOUT,
    base_url: str = SW_URL,
) -> dict[str, Any]:
    request_payload = payload or {}
    try:
        with httpx.Client(timeout=timeout, trust_env=False) as client:
            response = client.post(f"{base_url}{endpoint}", json=request_payload)
    except httpx.TimeoutException as exc:
        raise SolidWorksError(
            "SOLIDWORKS_BUSY",
            "SolidWorks 长时间没有响应，请检查是否有弹窗或模型正在重建。",
            str(exc),
        ) from exc
    except httpx.RequestError as exc:
        raise SolidWorksError(
            "BRIDGE_UNAVAILABLE",
            "无法连接 SolidWorks 插件，请确认插件已加载且端口 5100 可用。",
            str(exc),
        ) from exc

    try:
        data = response.json()
    except ValueError as exc:
        raise SolidWorksError(
            "INVALID_RESPONSE",
            "SolidWorks 插件返回了无法识别的内容。",
            f"HTTP {response.status_code}",
        ) from exc

    if response.is_error or not data.get("ok"):
        error = data.get("error") or {}
        raise SolidWorksError(
            str(error.get("code") or "INTERNAL_ERROR"),
            str(error.get("message") or "SolidWorks 操作失败。"),
            str(error.get("detail") or f"HTTP {response.status_code}"),
        )

    return data.get("data") or {}

_log = log
_call_sw = call_sw
