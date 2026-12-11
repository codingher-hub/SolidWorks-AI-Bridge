from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def create_sketch_on_face(face_id: int) -> dict[str, Any]:
    """在指定实体面上新建草图。"""
    _log(f"create_sketch_on_face face_id={face_id}")
    return bridge.call_sw(
        "/create_sketch_on_face",
        {"face_id": _ensure_face_id(face_id)},
        MODEL_TIMEOUT,
    )


@mcp.tool()
def create_sketch_on_plane(plane_index: int) -> dict[str, Any]:
    """在默认基准面上新建草图，0=前视，1=上视，2=右视。"""
    _log(f"create_sketch_on_plane plane_index={plane_index}")
    return bridge.call_sw(
        "/create_sketch_on_plane",
        {"plane_index": _ensure_plane_index(plane_index)},
        MODEL_TIMEOUT,
    )


def _sketch_line_payload(
    start_x_mm: float,
    start_y_mm: float,
    start_z_mm: float,
    end_x_mm: float,
    end_y_mm: float,
    end_z_mm: float,
) -> dict[str, float]:
    return {
        "start_x_mm": _ensure_finite(start_x_mm, "start_x_mm"),
        "start_y_mm": _ensure_finite(start_y_mm, "start_y_mm"),
        "start_z_mm": _ensure_finite(start_z_mm, "start_z_mm"),
        "end_x_mm": _ensure_finite(end_x_mm, "end_x_mm"),
        "end_y_mm": _ensure_finite(end_y_mm, "end_y_mm"),
        "end_z_mm": _ensure_finite(end_z_mm, "end_z_mm"),
    }


@mcp.tool()
def sketch_line(
    start_x_mm: float,
    start_y_mm: float,
    start_z_mm: float,
    end_x_mm: float,
    end_y_mm: float,
    end_z_mm: float,
) -> dict[str, Any]:
    """在当前草图里画一条直线，坐标单位为毫米。"""
    payload = _sketch_line_payload(
        start_x_mm,
        start_y_mm,
        start_z_mm,
        end_x_mm,
        end_y_mm,
        end_z_mm,
    )
    _log("sketch_line")
    return bridge.call_sw("/sketch_line", payload, MODEL_TIMEOUT)


@mcp.tool()
def sketch_centerline(
    start_x_mm: float,
    start_y_mm: float,
    start_z_mm: float,
    end_x_mm: float,
    end_y_mm: float,
    end_z_mm: float,
) -> dict[str, Any]:
    """在当前草图里画一条中心线，可用于旋转轴。"""
    payload = _sketch_line_payload(
        start_x_mm,
        start_y_mm,
        start_z_mm,
        end_x_mm,
        end_y_mm,
        end_z_mm,
    )
    _log("sketch_centerline")
    return bridge.call_sw("/sketch_centerline", payload, MODEL_TIMEOUT)


@mcp.tool()
def sketch_circle(
    center_x_mm: float,
    center_y_mm: float,
    center_z_mm: float,
    radius_mm: float,
) -> dict[str, Any]:
    """在当前草图里画圆。"""
    payload = {
        "center_x_mm": _ensure_finite(center_x_mm, "center_x_mm"),
        "center_y_mm": _ensure_finite(center_y_mm, "center_y_mm"),
        "center_z_mm": _ensure_finite(center_z_mm, "center_z_mm"),
        "radius_mm": _ensure_positive(radius_mm, "radius_mm"),
    }
    _log(f"sketch_circle radius_mm={payload['radius_mm']}")
    return bridge.call_sw("/sketch_circle", payload, MODEL_TIMEOUT)


@mcp.tool()
def sketch_rectangle(
    center_x_mm: float,
    center_y_mm: float,
    center_z_mm: float,
    length_mm: float,
    width_mm: float,
) -> dict[str, Any]:
    """在当前草图里画以中心定位的矩形。"""
    payload = {
        "center_x_mm": _ensure_finite(center_x_mm, "center_x_mm"),
        "center_y_mm": _ensure_finite(center_y_mm, "center_y_mm"),
        "center_z_mm": _ensure_finite(center_z_mm, "center_z_mm"),
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
    }
    _log(
        f"sketch_rectangle length_mm={payload['length_mm']} "
        f"width_mm={payload['width_mm']}"
    )
    return bridge.call_sw("/sketch_rectangle", payload, MODEL_TIMEOUT)


@mcp.tool()
def close_sketch() -> dict[str, Any]:
    """结束当前草图并返回草图特征名。"""
    _log("close_sketch")
    return bridge.call_sw("/close_sketch", {}, MODEL_TIMEOUT)
