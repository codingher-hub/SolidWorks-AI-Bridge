from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def capture_viewport(view: str = "isometric") -> Image:
    """截取 SolidWorks 当前模型视图，view 可选 isometric、front、top 或 right。"""
    selected = (view or "isometric").strip().lower()
    if selected not in {"isometric", "front", "top", "right"}:
        raise ValueError("view 只能是 isometric、front、top 或 right。")
    _log(f"capture_viewport view={selected}")
    data = bridge.call_sw("/capture_viewport", {"view": selected}, CAPTURE_TIMEOUT)
    image_base64 = data.get("image_base64")
    if not image_base64:
        raise SolidWorksError("CAPTURE_FAILED", "插件没有返回截图内容。")
    return Image(data=base64.b64decode(image_base64), format="png")


@mcp.tool()
def undo(steps: int = 1) -> str:
    """撤销最近的操作，steps 必须在 1 到 20 之间。"""
    count = int(steps)
    if count < 1 or count > MAX_STEPS:
        raise ValueError(f"steps 必须在 1 到 {MAX_STEPS} 之间。")
    _log(f"undo steps={count}")
    data = bridge.call_sw("/undo", {"steps": count}, MODEL_TIMEOUT)
    return f"已撤销 {data.get('undone_steps', count)} 步操作。"
