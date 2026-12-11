from typing import Any
import base64
import math

import bridge
from app import mcp
from mcp.server.fastmcp import Image
from bridge import CAPTURE_TIMEOUT, MODEL_TIMEOUT, QUERY_TIMEOUT, SolidWorksError, _log
from validators import _ensure_component_names, _ensure_edge_ids, _ensure_face_id, _ensure_face_ids, _ensure_feature_names, _ensure_finite, _ensure_holes, _ensure_non_negative, _ensure_pattern_count, _ensure_plane_index, _ensure_positive, _ensure_sketch_name

@mcp.tool()
def new_part() -> str:
    """新建一个空白零件文档，使用 SolidWorks 当前的默认零件模板。"""
    _log("new_part")
    data = bridge.call_sw("/new_part")
    return f"已新建零件：{data.get('title', '未命名')}"


@mcp.tool()
def create_box(length_mm: float, width_mm: float, height_mm: float) -> str:
    """在上视基准面创建一个以原点为中心的长方体，长度、宽度和高度单位为毫米。"""
    payload = {
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
        "height_mm": _ensure_positive(height_mm, "height_mm"),
    }
    _log("create_box")
    data = bridge.call_sw("/create_box", payload, MODEL_TIMEOUT)
    return (
        f"已创建长方体：{data.get('length_mm')} x {data.get('width_mm')} x "
        f"{data.get('height_mm')} mm，特征 {data.get('feature_name', '未知')}"
    )


@mcp.tool()
def create_plate(
    length_mm: float,
    width_mm: float,
    thickness_mm: float,
    corner_radius_mm: float = 0.0,
) -> dict[str, Any]:
    """创建以原点为中心的圆角底板，长度、宽度、厚度和圆角半径单位为毫米。"""
    payload = {
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
        "thickness_mm": _ensure_positive(thickness_mm, "thickness_mm"),
        "corner_radius_mm": _ensure_non_negative(corner_radius_mm, "corner_radius_mm"),
    }
    if payload["corner_radius_mm"] >= min(payload["length_mm"], payload["width_mm"]) / 2.0:
        raise ValueError("corner_radius_mm 必须小于底板短边的一半。")

    _log(
        f"create_plate length_mm={payload['length_mm']} width_mm={payload['width_mm']} "
        f"thickness_mm={payload['thickness_mm']} corner_radius_mm={payload['corner_radius_mm']}"
    )
    return bridge.call_sw("/create_plate", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_mounting_plate(
    length_mm: float,
    width_mm: float,
    thickness_mm: float,
    corner_radius_mm: float,
    hole_diameter_mm: float,
    hole_inset_mm: float,
    through_all: bool = True,
) -> dict[str, Any]:
    """创建带四角安装孔的圆角底板，所有长度单位为毫米。"""
    payload = {
        "length_mm": _ensure_positive(length_mm, "length_mm"),
        "width_mm": _ensure_positive(width_mm, "width_mm"),
        "thickness_mm": _ensure_positive(thickness_mm, "thickness_mm"),
        "corner_radius_mm": _ensure_non_negative(corner_radius_mm, "corner_radius_mm"),
        "hole_diameter_mm": _ensure_positive(hole_diameter_mm, "hole_diameter_mm"),
        "hole_inset_mm": _ensure_positive(hole_inset_mm, "hole_inset_mm"),
        "through_all": bool(through_all),
    }
    if payload["corner_radius_mm"] >= min(payload["length_mm"], payload["width_mm"]) / 2.0:
        raise ValueError("corner_radius_mm 必须小于底板短边的一半。")
    if payload["hole_inset_mm"] <= payload["hole_diameter_mm"] / 2.0:
        raise ValueError("hole_inset_mm 必须大于孔半径。")
    if payload["hole_inset_mm"] >= min(payload["length_mm"], payload["width_mm"]) / 2.0:
        raise ValueError("hole_inset_mm 必须小于底板短边的一半。")

    _log(
        f"create_mounting_plate length_mm={payload['length_mm']} width_mm={payload['width_mm']} "
        f"hole_diameter_mm={payload['hole_diameter_mm']} hole_inset_mm={payload['hole_inset_mm']}"
    )
    return bridge.call_sw("/create_mounting_plate", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_model(density_kg_m3: float = 7850.0) -> dict[str, Any]:
    """读取当前零件的包围盒、体积、表面积和质量，密度单位是 kg/m³。"""
    payload = {
        "density_kg_m3": _ensure_positive(
            density_kg_m3,
            "density_kg_m3",
            maximum=100000.0,
        )
    }
    _log(f"inspect_model density_kg_m3={payload['density_kg_m3']}")
    return bridge.call_sw("/inspect_model", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_spur_gear(
    module_mm: float,
    teeth: int,
    pressure_angle_deg: float,
    face_width_mm: float,
    bore_diameter_mm: float,
) -> dict[str, Any]:
    """创建标准外啮合直齿轮。齿轮中心位于全局原点，轴线沿草图平面法向，长度单位为毫米，角度单位为度。"""
    payload = {
        "module_mm": _ensure_positive(module_mm, "module_mm"),
        "teeth": int(teeth),
        "pressure_angle_deg": _ensure_finite(pressure_angle_deg, "pressure_angle_deg"),
        "face_width_mm": _ensure_positive(face_width_mm, "face_width_mm"),
        "bore_diameter_mm": _ensure_finite(bore_diameter_mm, "bore_diameter_mm"),
    }
    if payload["teeth"] != teeth or payload["teeth"] < 6 or payload["teeth"] > 300:
        raise ValueError("teeth 必须是 6 到 300 之间的整数。")
    if not 10.0 <= payload["pressure_angle_deg"] <= 35.0:
        raise ValueError("pressure_angle_deg 必须在 10 到 35 度之间。")
    if payload["bore_diameter_mm"] < 0.0:
        raise ValueError("bore_diameter_mm 不能小于 0。")

    _log(
        f"create_spur_gear module_mm={payload['module_mm']} teeth={payload['teeth']} "
        f"pressure_angle_deg={payload['pressure_angle_deg']}"
    )
    return bridge.call_sw("/create_spur_gear", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_faces() -> dict[str, Any]:
    """扫描当前零件的所有实体面，返回 face_id、面积、法向量、全局中心坐标和包围盒，单位均为毫米。"""
    _log("inspect_faces")
    return bridge.call_sw("/inspect_faces", timeout=MODEL_TIMEOUT)


@mcp.tool()
def inspect_edges() -> dict[str, Any]:
    """扫描当前零件的所有实体边，返回 edge_id、曲线类型、长度、端点、中点、方向向量和相邻面数量，单位均为毫米。"""
    _log("inspect_edges")
    return bridge.call_sw("/inspect_edges", timeout=MODEL_TIMEOUT)


@mcp.tool()
def fillet_edges(edge_ids: list[int], radius_mm: float) -> dict[str, Any]:
    """按最近一次 inspect_edges 返回的边编号创建等半径圆角，半径单位为毫米。"""
    payload = {
        "edge_ids": _ensure_edge_ids(edge_ids),
        "radius_mm": _ensure_positive(radius_mm, "radius_mm"),
    }
    _log(f"fillet_edges edge_ids={payload['edge_ids']} radius_mm={payload['radius_mm']}")
    return bridge.call_sw("/fillet_edges", payload, MODEL_TIMEOUT)


@mcp.tool()
def chamfer_edges(
    edge_ids: list[int],
    distance_mm: float,
    angle_deg: float = 45.0,
) -> dict[str, Any]:
    """按最近一次 inspect_edges 返回的边编号创建倒角，距离单位为毫米，角度单位为度。"""
    angle = _ensure_finite(angle_deg, "angle_deg")
    if not 0.0 < angle < 90.0:
        raise ValueError("angle_deg 必须大于 0 并小于 90 度。")

    payload = {
        "edge_ids": _ensure_edge_ids(edge_ids),
        "distance_mm": _ensure_positive(distance_mm, "distance_mm"),
        "angle_deg": angle,
    }
    _log(
        f"chamfer_edges edge_ids={payload['edge_ids']} distance_mm={payload['distance_mm']} "
        f"angle_deg={payload['angle_deg']}"
    )
    return bridge.call_sw("/chamfer_edges", payload, MODEL_TIMEOUT)

