from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def new_assembly() -> dict[str, Any]:
    """使用 SolidWorks 默认装配体模板新建装配体。"""
    _log("new_assembly")
    return bridge.call_sw("/new_assembly", {}, MODEL_TIMEOUT)


@mcp.tool()
def insert_component(
    path: str,
    x_mm: float = 0.0,
    y_mm: float = 0.0,
    z_mm: float = 0.0,
    configuration: str = "",
) -> dict[str, Any]:
    """向当前装配体插入已保存的零件，位置单位为毫米。"""
    normalized = str(path).strip()
    if not normalized:
        raise ValueError("path 不能为空。")

    payload = {
        "path": normalized,
        "configuration": str(configuration).strip(),
        "x_mm": _ensure_finite(x_mm, "x_mm"),
        "y_mm": _ensure_finite(y_mm, "y_mm"),
        "z_mm": _ensure_finite(z_mm, "z_mm"),
    }
    _log(
        f"insert_component path={payload['path']} "
        f"position=({payload['x_mm']},{payload['y_mm']},{payload['z_mm']})"
    )
    return bridge.call_sw("/insert_component", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_assembly() -> dict[str, Any]:
    """列出当前装配体的零件、路径、位置和实体数量。"""
    _log("inspect_assembly")
    return bridge.call_sw("/inspect_assembly", {}, QUERY_TIMEOUT)


@mcp.tool()
def inspect_assembly_faces() -> dict[str, Any]:
    """扫描当前装配体的所有零件面，返回可用于配合的面编号。"""
    _log("inspect_assembly_faces")
    return bridge.call_sw("/inspect_assembly_faces", {}, MODEL_TIMEOUT)


@mcp.tool()
def add_assembly_mate(
    face_id1: int,
    face_id2: int,
    mate_type: str = "coincident",
    align: str = "closest",
    flip: bool = False,
    distance_mm: float = 0.0,
    angle_deg: float = 0.0,
) -> dict[str, Any]:
    """在两个装配面之间添加配合，面编号来自 inspect_assembly_faces。"""
    normalized_type, normalized_align, normalized_distance, normalized_angle = _normalize_mate_options(
        mate_type, align, distance_mm, angle_deg
    )
    payload = {
        "face_id1": _ensure_mate_face_id(face_id1, face_id2, 1),
        "face_id2": _ensure_mate_face_id(face_id1, face_id2, 2),
        "mate_type": normalized_type,
        "align": normalized_align,
        "flip": bool(flip),
        "distance_mm": normalized_distance,
        "angle_deg": normalized_angle,
    }
    _log(
        f"add_assembly_mate face_id1={payload['face_id1']} face_id2={payload['face_id2']} "
        f"mate_type={normalized_type} align={normalized_align}"
    )
    return bridge.call_sw("/add_assembly_mate", payload, MODEL_TIMEOUT)


def _ensure_mate_face_id(face_id1, face_id2, index: int) -> int:
    first = int(face_id1)
    second = int(face_id2)
    if first < 1 or second < 1:
        raise ValueError("face_id1 和 face_id2 必须是正整数。")
    if first == second:
        raise ValueError("face_id1 和 face_id2 不能相同。")
    return first if index == 1 else second


def _normalize_mate_options(mate_type, align, distance_mm, angle_deg):
    normalized_type = str(mate_type).strip().lower()
    if normalized_type not in {"coincident", "concentric", "perpendicular", "parallel", "distance", "angle"}:
        raise ValueError("mate_type 只支持 coincident、concentric、perpendicular、parallel、distance、angle。")
    normalized_align = str(align).strip().lower()
    if normalized_align not in {"closest", "aligned", "anti_aligned"}:
        raise ValueError("align 只支持 closest、aligned、anti_aligned。")
    normalized_distance = _ensure_non_negative(distance_mm, "distance_mm")
    normalized_angle = _ensure_non_negative(angle_deg, "angle_deg")
    if normalized_type == "distance" and normalized_distance <= 0:
        raise ValueError("distance 配合要求 distance_mm 大于 0。")
    if normalized_type == "angle" and normalized_angle <= 0:
        raise ValueError("angle 配合要求 angle_deg 大于 0。")
    return normalized_type, normalized_align, normalized_distance, normalized_angle


@mcp.tool()
def explode_assembly(
    mode: str = "auto",
    component_names: list[str] | None = None,
    distance_mm: float = 20.0,
    direction: str = "z",
    reverse: bool = False,
    rotation_deg: float = 0.0,
    rotate_about_origin: bool = False,
    auto_space: bool = False,
) -> dict[str, Any]:
    """创建装配爆炸视图，mode=auto 自动爆炸，mode=step 按指定方向和距离爆炸。"""
    normalized_mode = str(mode).strip().lower()
    if normalized_mode not in {"auto", "step"}:
        raise ValueError("mode 只支持 auto 或 step。")

    normalized_direction = str(direction).strip().lower()
    if normalized_direction not in {"x", "y", "z"}:
        raise ValueError("direction 只支持 x、y、z。")

    normalized_distance = _ensure_positive(distance_mm, "distance_mm")
    normalized_rotation = _ensure_non_negative(rotation_deg, "rotation_deg")
    if normalized_rotation > 360.0:
        raise ValueError("rotation_deg 不能超过 360 度。")
    names = _ensure_component_names(component_names, False)
    if normalized_mode == "step" and not names:
        raise ValueError("step 模式需要提供 component_names。")

    payload = {
        "mode": normalized_mode,
        "component_names": names,
        "distance_mm": normalized_distance,
        "direction": normalized_direction,
        "reverse": bool(reverse),
        "rotation_deg": normalized_rotation,
        "rotate_about_origin": bool(rotate_about_origin),
        "auto_space": bool(auto_space),
    }
    _log(
        f"explode_assembly mode={normalized_mode} "
        f"components={len(names)} distance_mm={normalized_distance}"
    )
    return bridge.call_sw("/explode_assembly", payload, MODEL_TIMEOUT)


@mcp.tool()
def collapse_exploded() -> dict[str, Any]:
    """收起当前装配体的爆炸视图。"""
    _log("collapse_exploded")
    return bridge.call_sw("/collapse_exploded", {}, MODEL_TIMEOUT)


@mcp.tool()
def check_interference(
    treat_coincidence_as_interference: bool = False,
    include_multibody: bool = True,
    ignore_hidden_bodies: bool = True,
) -> dict[str, Any]:
    """检查装配体干涉，返回干涉数量和每个干涉的体积与零件。"""
    payload = {
        "treat_coincidence_as_interference": bool(
            treat_coincidence_as_interference
        ),
        "include_multibody": bool(include_multibody),
        "ignore_hidden_bodies": bool(ignore_hidden_bodies),
    }
    _log("check_interference")
    return bridge.call_sw("/check_interference", payload, MODEL_TIMEOUT)

