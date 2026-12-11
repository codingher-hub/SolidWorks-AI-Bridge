from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def linear_pattern(
    feature_names: list[str],
    direction_edge_id: int,
    count: int,
    spacing_mm: float,
    direction_edge2_id: int = 0,
    count2: int = 1,
    spacing2_mm: float = 0.0,
    reverse1: bool = False,
    reverse2: bool = False,
) -> dict[str, Any]:
    """按直线方向阵列已有特征，方向和特征来自当前模型的扫描结果。"""
    direction_edge = int(direction_edge_id)
    if direction_edge < 1:
        raise ValueError("direction_edge_id 必须是正整数。")

    normalized_count2 = int(count2)
    if normalized_count2 < 1:
        raise ValueError("count2 必须是大于 0 的整数。")

    payload = {
        "feature_names": _ensure_feature_names(feature_names),
        "direction_edge_id": direction_edge,
        "count": _ensure_pattern_count(count),
        "spacing_mm": _ensure_positive(spacing_mm, "spacing_mm"),
        "direction_edge2_id": int(direction_edge2_id),
        "count2": normalized_count2,
        "spacing2_mm": _ensure_non_negative(spacing2_mm, "spacing2_mm"),
        "reverse1": bool(reverse1),
        "reverse2": bool(reverse2),
    }
    if normalized_count2 > 1:
        if payload["direction_edge2_id"] < 1:
            raise ValueError("使用第二方向时，direction_edge2_id 必须是正整数。")
        if payload["spacing2_mm"] <= 0:
            raise ValueError("使用第二方向时，spacing2_mm 必须大于 0。")

    _log(
        f"linear_pattern features={len(payload['feature_names'])} "
        f"direction_edge_id={payload['direction_edge_id']} count={payload['count']} "
        f"spacing_mm={payload['spacing_mm']}"
    )
    return bridge.call_sw("/linear_pattern", payload, MODEL_TIMEOUT)


@mcp.tool()
def circular_pattern(
    feature_names: list[str],
    count: int,
    spacing_deg: float,
    axis_edge_id: int = 0,
    axis_face_id: int = 0,
    reverse: bool = False,
    equal_spacing: bool = True,
) -> dict[str, Any]:
    """绕直线边或圆柱面阵列已有特征，spacing_deg 是相邻实例夹角。"""
    edge_id = int(axis_edge_id)
    face_id = int(axis_face_id)
    if (edge_id > 0) == (face_id > 0):
        raise ValueError("axis_edge_id 和 axis_face_id 必须且只能提供一个。")

    spacing = _ensure_positive(spacing_deg, "spacing_deg")
    if spacing >= 360.0:
        raise ValueError("spacing_deg 必须小于 360 度。")

    payload = {
        "feature_names": _ensure_feature_names(feature_names),
        "axis_edge_id": edge_id,
        "axis_face_id": face_id,
        "count": _ensure_pattern_count(count),
        "spacing_deg": spacing,
        "reverse": bool(reverse),
        "equal_spacing": bool(equal_spacing),
    }

    _log(
        f"circular_pattern features={len(payload['feature_names'])} "
        f"axis_edge_id={payload['axis_edge_id']} axis_face_id={payload['axis_face_id']} "
        f"count={payload['count']} spacing_deg={payload['spacing_deg']}"
    )
    return bridge.call_sw("/circular_pattern", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_standard_holes_on_face(
    face_id: int,
    holes: list[dict[str, float]],
    size: str,
    standard: str = "iso",
    fastener: str = "socket_head_cap_screw",
    hole_type: str = "counterbore",
    through_all: bool = True,
    depth_mm: float = 0.0,
    hole_diameter_mm: float = 0.0,
    counterbore_diameter_mm: float = 0.0,
    counterbore_depth_mm: float = 0.0,
    head_clearance_mm: float = 0.0,
) -> dict[str, Any]:
    """用 Hole Wizard 创建标准安装孔，尺寸如 M3、M4、M5、M6、M8。"""
    normalized_standard, normalized_fastener, normalized_hole_type, normalized_size = _normalize_hole_options(
        standard, fastener, hole_type, size
    )

    normalized_depth = _ensure_non_negative(depth_mm, "depth_mm")
    if not through_all and normalized_depth <= 0:
        raise ValueError("未使用 through_all 时，depth_mm 必须大于 0。")

    hole_diameter, counterbore_diameter, counterbore_depth, head_clearance = _normalize_hole_dimensions(
        hole_diameter_mm, counterbore_diameter_mm, counterbore_depth_mm, head_clearance_mm
    )

    payload = {
        "face_id": _ensure_face_id(face_id),
        "holes": _ensure_holes(holes),
        "standard": normalized_standard,
        "fastener": normalized_fastener,
        "size": normalized_size,
        "hole_type": normalized_hole_type,
        "through_all": bool(through_all),
        "depth_mm": normalized_depth,
        "hole_diameter_mm": hole_diameter,
        "counterbore_diameter_mm": counterbore_diameter,
        "counterbore_depth_mm": counterbore_depth,
        "head_clearance_mm": head_clearance,
    }

    _log(
        f"create_standard_holes_on_face face_id={payload['face_id']} "
        f"holes={len(payload['holes'])} standard={payload['standard']} "
        f"fastener={payload['fastener']} size={payload['size']} type={payload['hole_type']}"
    )
    return bridge.call_sw("/create_standard_holes_on_face", payload, MODEL_TIMEOUT)


def _normalize_hole_options(standard, fastener, hole_type, size):
    normalized_standard = str(standard).strip().lower()
    if normalized_standard not in {"iso", "ansi_metric", "gb", "din", "jis"}:
        raise ValueError("standard 只支持 iso、ansi_metric、gb、din、jis。")
    normalized_fastener = str(fastener).strip().lower()
    if normalized_fastener not in {"socket_head_cap_screw", "hex_cap_screw", "flat_head_82", "pan_head"}:
        raise ValueError("fastener 只支持 socket_head_cap_screw、hex_cap_screw、flat_head_82、pan_head。")
    normalized_hole_type = str(hole_type).strip().lower()
    if normalized_hole_type not in {"counterbore", "countersink", "simple"}:
        raise ValueError("hole_type 只支持 counterbore、countersink、simple。")
    normalized_size = str(size).strip().upper()
    if not normalized_size:
        raise ValueError("size 不能为空，例如 M6。")
    return normalized_standard, normalized_fastener, normalized_hole_type, normalized_size


def _normalize_hole_dimensions(hole_diameter_mm, counterbore_diameter_mm, counterbore_depth_mm, head_clearance_mm):
    hole_diameter = _ensure_non_negative(hole_diameter_mm, "hole_diameter_mm")
    counterbore_diameter = _ensure_non_negative(counterbore_diameter_mm, "counterbore_diameter_mm")
    counterbore_depth = _ensure_non_negative(counterbore_depth_mm, "counterbore_depth_mm")
    head_clearance = _ensure_non_negative(head_clearance_mm, "head_clearance_mm")
    if hole_diameter > 0 and counterbore_diameter > 0 and counterbore_diameter <= hole_diameter:
        raise ValueError("counterbore_diameter_mm 必须大于 hole_diameter_mm。")
    return hole_diameter, counterbore_diameter, counterbore_depth, head_clearance

