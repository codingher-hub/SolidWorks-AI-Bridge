from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def solidworks_health() -> dict[str, Any]:
    """检查 SolidWorks 插件连接、当前文档和面缓存状态。"""
    _log("solidworks_health")
    return bridge.call_sw("/health")


@mcp.tool()
def save_document(path: str) -> dict[str, Any]:
    """把当前零件或装配体保存到指定的绝对路径。"""
    normalized = str(path).strip()
    if not normalized:
        raise ValueError("path 不能为空。")
    _log(f"save_document path={normalized}")
    return bridge.call_sw("/save_document", {"path": normalized}, MODEL_TIMEOUT)


@mcp.tool()
def new_document(type: str = "part", template_path: str = "") -> dict[str, Any]:
    """新建文档，type 支持 part、assembly、drawing。"""
    normalized_type = str(type).strip().lower()
    if normalized_type not in {"part", "assembly", "drawing"}:
        raise ValueError("type 只支持 part、assembly、drawing。")
    payload = {
        "type": normalized_type,
        "template_path": str(template_path).strip(),
    }
    _log(f"new_document type={normalized_type}")
    return bridge.call_sw("/new_document", payload, MODEL_TIMEOUT)


@mcp.tool()
def open_document(
    path: str,
    configuration: str = "",
    read_only: bool = False,
    lightweight: bool = False,
    activate: bool = True,
    silent: bool = True,
) -> dict[str, Any]:
    """打开 .sldprt、.sldasm 或 .slddrw 文档。"""
    normalized = str(path).strip()
    if not normalized:
        raise ValueError("path 不能为空。")
    payload = {
        "path": normalized,
        "configuration": str(configuration).strip(),
        "read_only": bool(read_only),
        "lightweight": bool(lightweight),
        "activate": bool(activate),
        "silent": bool(silent),
    }
    _log(f"open_document path={normalized} activate={payload['activate']}")
    return bridge.call_sw("/open_document", payload, MODEL_TIMEOUT)


@mcp.tool()
def activate_document(name: str = "", path: str = "") -> dict[str, Any]:
    """切换到已打开的文档，可按标题或绝对路径指定。"""
    normalized_name = str(name).strip()
    normalized_path = str(path).strip()
    if not normalized_name and not normalized_path:
        raise ValueError("name 和 path 至少要提供一个。")
    payload = {"name": normalized_name, "path": normalized_path}
    _log(f"activate_document name={normalized_name} path={normalized_path}")
    return bridge.call_sw("/activate_document", payload, MODEL_TIMEOUT)


@mcp.tool()
def close_document(name: str = "", path: str = "", save: bool = False) -> dict[str, Any]:
    """关闭已打开的文档，可按标题或路径指定，save=True 时先保存。"""
    normalized_name = str(name).strip()
    normalized_path = str(path).strip()
    if not normalized_name and not normalized_path:
        raise ValueError("name 和 path 至少要提供一个。")
    payload = {
        "name": normalized_name,
        "path": normalized_path,
        "save": bool(save),
    }
    _log(f"close_document name={normalized_name} path={normalized_path} save={payload['save']}")
    return bridge.call_sw("/close_document", payload, MODEL_TIMEOUT)


@mcp.tool()
def save_active_document() -> dict[str, Any]:
    """原地保存当前文档；没有保存路径时请改用另存。"""
    _log("save_active_document")
    return bridge.call_sw("/save_active_document", {}, MODEL_TIMEOUT)


@mcp.tool()
def save_document_as(path: str) -> dict[str, Any]:
    """把当前文档另存到指定绝对路径。"""
    normalized = str(path).strip()
    if not normalized:
        raise ValueError("path 不能为空。")
    _log(f"save_document_as path={normalized}")
    return bridge.call_sw("/save_document_as", {"path": normalized}, MODEL_TIMEOUT)


@mcp.tool()
def list_documents() -> dict[str, Any]:
    """列出当前 SolidWorks 打开的所有文档和活动文档。"""
    _log("list_documents")
    return bridge.call_sw("/list_documents", {}, QUERY_TIMEOUT)
