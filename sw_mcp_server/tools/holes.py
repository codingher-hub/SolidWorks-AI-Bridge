from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def cut_circles_on_face(
    face_id: int,
    diameter_mm: float,
    holes: list[dict[str, float]],
    through_all: bool = True,
    depth_mm: float = 0.0,
    reverse: bool = False,
) -> dict[str, Any]:
    """在指定实体面上一次切除多个圆孔，孔心使用模型全局坐标，长度单位为毫米。"""
    normalized_holes = _ensure_holes(holes)

    payload = {
        "face_id": _ensure_face_id(face_id),
        "diameter_mm": _ensure_positive(diameter_mm, "diameter_mm"),
        "holes": normalized_holes,
        "through_all": bool(through_all),
        "depth_mm": _ensure_non_negative(depth_mm, "depth_mm"),
        "reverse": bool(reverse),
    }
    if not payload["through_all"] and payload["depth_mm"] <= 0:
        raise ValueError("未使用 through_all 时，depth_mm 必须大于 0。")

    _log(f"cut_circles_on_face face_id={payload['face_id']} holes={len(normalized_holes)}")
    return bridge.call_sw("/cut_circles_on_face", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_rectangular_boss_on_face(
    face_id: int,
    center_x_mm: float,
    center_y_mm: float,
    center_z_mm: float,
    length_mm: float,
    width_mm: float,
    height_mm: float,
    reverse: bool = False,
) -> dict[str, Any]:
    """在指定实体面上创建矩形凸台，中心使用模型全局坐标，长度单位为毫米。"""
    payload = {
        "face_id": _ensure_face_id(face_id),
        "center_x_mm": _ensure_finite(center_x_mm, "center_x_mm"),
        "center_y_mm": _ensure_finite(center_y_mm, "center_y_mm"),
        "center_z_mm": _ensure_finite(center_z_mm, "center_z_mm"),
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
        "depth_mm": _ensure_positive(height_mm, "height_mm"),
        "is_cut": False,
        "reverse": bool(reverse),
    }
    _log(
        f"create_rectangular_boss_on_face face_id={payload['face_id']} "
        f"length_mm={payload['length_mm']} width_mm={payload['width_mm']} height_mm={payload['depth_mm']}"
    )
    return bridge.call_sw("/extrude_rectangle_on_face", payload, MODEL_TIMEOUT)


@mcp.tool()
def cut_rectangular_pocket_on_face(
    face_id: int,
    center_x_mm: float,
    center_y_mm: float,
    center_z_mm: float,
    length_mm: float,
    width_mm: float,
    depth_mm: float,
    reverse: bool = False,
) -> dict[str, Any]:
    """在指定实体面上切矩形凹槽，中心使用模型全局坐标，长度单位为毫米。"""
    payload = {
        "face_id": _ensure_face_id(face_id),
        "center_x_mm": _ensure_finite(center_x_mm, "center_x_mm"),
        "center_y_mm": _ensure_finite(center_y_mm, "center_y_mm"),
        "center_z_mm": _ensure_finite(center_z_mm, "center_z_mm"),
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
        "depth_mm": _ensure_positive(depth_mm, "depth_mm"),
        "is_cut": True,
        "reverse": bool(reverse),
    }
    _log(
        f"cut_rectangular_pocket_on_face face_id={payload['face_id']} "
        f"length_mm={payload['length_mm']} width_mm={payload['width_mm']} depth_mm={payload['depth_mm']}"
    )
    return bridge.call_sw("/extrude_rectangle_on_face", payload, MODEL_TIMEOUT)


@mcp.tool()
def cut_counterbore_holes_on_face(
    face_id: int,
    hole_diameter_mm: float,
    counterbore_diameter_mm: float,
    counterbore_depth_mm: float,
    holes: list[dict[str, float]],
    through_all: bool = True,
    hole_depth_mm: float = 0.0,
) -> dict[str, Any]:
    """在指定实体面上创建通孔加沉台，孔心使用模型全局坐标，长度单位为毫米。"""
    hole_diameter = _ensure_positive(hole_diameter_mm, "hole_diameter_mm")
    counterbore_diameter = _ensure_positive(
        counterbore_diameter_mm,
        "counterbore_diameter_mm",
    )
    if counterbore_diameter <= hole_diameter:
        raise ValueError("counterbore_diameter_mm 必须大于 hole_diameter_mm。")

    payload = {
        "face_id": _ensure_face_id(face_id),
        "hole_diameter_mm": hole_diameter,
        "counterbore_diameter_mm": counterbore_diameter,
        "counterbore_depth_mm": _ensure_positive(
            counterbore_depth_mm,
            "counterbore_depth_mm",
        ),
        "holes": _ensure_holes(holes),
        "through_all": bool(through_all),
        "hole_depth_mm": _ensure_non_negative(hole_depth_mm, "hole_depth_mm"),
    }
    if not payload["through_all"] and payload["hole_depth_mm"] <= 0:
        raise ValueError("未使用 through_all 时，hole_depth_mm 必须大于 0。")

    _log(
        f"cut_counterbore_holes_on_face face_id={payload['face_id']} "
        f"holes={len(payload['holes'])} counterbore_depth_mm={payload['counterbore_depth_mm']}"
    )
    return bridge.call_sw("/cut_counterbore_holes_on_face", payload, MODEL_TIMEOUT)


@mcp.tool()
def extrude_circle_on_face(
    face_id: int,
    center_x_mm: float,
    center_y_mm: float,
    center_z_mm: float,
    radius_mm: float,
    depth_mm: float,
    is_cut: bool = False,
    reverse: bool = False,
) -> str:
    """在指定实体面上画圆并拉伸。圆心使用模型全局坐标，单位为毫米；插件会自动转换到草图坐标。"""
    payload = {
        "face_id": _ensure_face_id(face_id),
        "center_x_mm": _ensure_finite(center_x_mm, "center_x_mm"),
        "center_y_mm": _ensure_finite(center_y_mm, "center_y_mm"),
        "center_z_mm": _ensure_finite(center_z_mm, "center_z_mm"),
        "radius_mm": _ensure_positive(radius_mm, "radius_mm"),
        "depth_mm": _ensure_positive(depth_mm, "depth_mm"),
        "is_cut": bool(is_cut),
        "reverse": bool(reverse),
    }
    _log(f"extrude_circle_on_face face_id={payload['face_id']} cut={payload['is_cut']}")
    data = bridge.call_sw("/extrude_circle_on_face", payload, MODEL_TIMEOUT)
    action = "拉伸切除" if data.get("type") == "cut" else "拉伸凸台"
    return f"已创建{action}：{data.get('feature_name', '未知特征')}"

