from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def extrude_sketch(
    sketch_name: str,
    depth_mm: float,
    is_cut: bool = False,
    through_all: bool = False,
    reverse: bool = False,
    draft_angle_deg: float = 0.0,
    merge: bool = True,
) -> dict[str, Any]:
    """用已有草图做拉伸凸台或切除。"""
    name = _ensure_sketch_name(sketch_name)
    depth = _ensure_non_negative(depth_mm, "depth_mm")
    draft = _ensure_non_negative(draft_angle_deg, "draft_angle_deg")
    if draft >= 89.0:
        raise ValueError("draft_angle_deg 必须小于 89 度。")
    if not through_all and depth <= 0:
        raise ValueError("未使用 through_all 时，depth_mm 必须大于 0。")

    payload = {
        "sketch_name": name,
        "depth_mm": depth,
        "is_cut": bool(is_cut),
        "through_all": bool(through_all),
        "reverse": bool(reverse),
        "draft_angle_deg": draft,
        "merge": bool(merge),
    }
    _log(f"extrude_sketch sketch={name} depth_mm={depth} cut={payload['is_cut']}")
    return bridge.call_sw("/extrude_sketch", payload, MODEL_TIMEOUT)


@mcp.tool()
def revolve_sketch(
    sketch_name: str,
    axis_edge_id: int,
    angle_deg: float = 360.0,
    is_cut: bool = False,
    reverse: bool = False,
    merge: bool = True,
) -> dict[str, Any]:
    """用已有草图和直线边作为旋转轴创建旋转特征。"""
    name = _ensure_sketch_name(sketch_name)
    axis_edge = int(axis_edge_id)
    if axis_edge < 1:
        raise ValueError("axis_edge_id 必须是正整数。")

    angle = _ensure_positive(angle_deg, "angle_deg")
    if angle > 360.0:
        raise ValueError("angle_deg 不能超过 360 度。")

    payload = {
        "sketch_name": name,
        "axis_edge_id": axis_edge,
        "angle_deg": angle,
        "is_cut": bool(is_cut),
        "reverse": bool(reverse),
        "merge": bool(merge),
    }
    _log(f"revolve_sketch sketch={name} axis_edge_id={axis_edge} angle_deg={angle}")
    return bridge.call_sw("/revolve_sketch", payload, MODEL_TIMEOUT)


@mcp.tool()
def mirror_features(
    feature_names: list[str],
    plane_index: int,
    merge: bool = True,
    geometry_pattern: bool = False,
) -> dict[str, Any]:
    """把已有特征镜像到指定默认基准面，0=前视，1=上视，2=右视。"""
    payload = {
        "feature_names": _ensure_feature_names(feature_names),
        "plane_index": _ensure_plane_index(plane_index),
        "merge": bool(merge),
        "geometry_pattern": bool(geometry_pattern),
    }
    _log(
        f"mirror_features features={len(payload['feature_names'])} "
        f"plane_index={payload['plane_index']}"
    )
    return bridge.call_sw("/mirror_features", payload, MODEL_TIMEOUT)


@mcp.tool()
def shell_faces(
    face_ids: list[int],
    thickness_mm: float,
    outward: bool = False,
) -> dict[str, Any]:
    """按指定开口面创建抽壳，face_ids 为空表示封闭抽壳。"""
    payload = {
        "face_ids": _ensure_face_ids(face_ids),
        "thickness_mm": _ensure_positive(thickness_mm, "thickness_mm"),
        "outward": bool(outward),
    }
    _log(
        f"shell_faces faces={len(payload['face_ids'])} "
        f"thickness_mm={payload['thickness_mm']}"
    )
    return bridge.call_sw("/shell_faces", payload, MODEL_TIMEOUT)
