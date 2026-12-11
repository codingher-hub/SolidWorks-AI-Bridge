from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def create_subassembly(path: str, component_names: list[str]) -> dict[str, Any]:
    """把选中的零部件生成子装配，父装配体需要先保存。"""
    normalized = str(path).strip()
    if not normalized.lower().endswith(".sldasm"):
        raise ValueError("path 必须是 .sldasm 子装配的绝对路径。")
    names = _ensure_component_names(component_names, True)
    payload = {"path": normalized, "component_names": names}
    _log(f"create_subassembly path={normalized} components={len(names)}")
    return bridge.call_sw("/create_subassembly", payload, MODEL_TIMEOUT)


@mcp.tool()
def set_assembly_lightweight(
    component_names: list[str] | None = None,
    mode: str = "lightweight",
) -> dict[str, Any]:
    """把装配体零部件设为轻化或还原，component_names 为空表示整个装配体。"""
    normalized_mode = str(mode).strip().lower()
    if normalized_mode not in {"lightweight", "resolved"}:
        raise ValueError("mode 只支持 lightweight 或 resolved。")
    names = _ensure_component_names(component_names, False)
    payload = {"component_names": names, "mode": normalized_mode}
    _log(f"set_assembly_lightweight mode={normalized_mode} components={len(names)}")
    return bridge.call_sw("/set_assembly_lightweight", payload, MODEL_TIMEOUT)

