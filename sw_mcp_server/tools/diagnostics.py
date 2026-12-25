import math
from typing import Any

import bridge
from app import mcp
from bridge import MODEL_TIMEOUT, QUERY_TIMEOUT, _log


def _text(value: str, field: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ValueError(f"{field} 不能为空。")
    return value.strip()


def _finite(value: float, field: str) -> float:
    if isinstance(value, bool):
        raise ValueError(f"{field} 必须是有限数。")
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{field} 必须是有限数。") from exc
    if not math.isfinite(number):
        raise ValueError(f"{field} 必须是有限数。")
    return number


def _optional_name(value: str, field: str) -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    return value.strip()


def _permitted(payload: dict[str, Any]) -> dict[str, Any]:
    return {key: value for key, value in payload.items() if value is not None}


@mcp.tool()
def inspect_assembly_constraints(
    include_mates: bool = True,
    include_components: bool = True,
) -> dict[str, Any]:
    """读取装配体约束和配合，返回组件约束状态及可核对的配合证据，不代替运动仿真。"""
    payload = {
        "include_mates": bool(include_mates),
        "include_components": bool(include_components),
    }
    _log("inspect_assembly_constraints")
    return bridge.call_sw("/inspect_assembly_constraints", payload, QUERY_TIMEOUT)


@mcp.tool()
def inspect_dimensions(component_name: str = "") -> dict[str, Any]:
    """扫描当前文档或装配零件的真实尺寸，返回完整尺寸名、值、单位和驱动状态。"""
    normalized = _optional_name(component_name, "component_name")
    payload = {} if not normalized else {"component_name": normalized}
    _log("inspect_dimensions")
    return bridge.call_sw("/inspect_dimensions", payload, QUERY_TIMEOUT)


@mcp.tool()
def set_dimension(
    dimension_name: str,
    value: float,
    component_name: str = "",
) -> dict[str, Any]:
    """修改一个驱动尺寸并重建；长度 mm、角度 deg，使用 inspect_dimensions 返回的名称。"""
    payload: dict[str, Any] = {
        "dimension_name": _text(dimension_name, "dimension_name"),
        "value": _finite(value, "value"),
    }
    if payload["value"] <= 0.0:
        raise ValueError("value 必须大于 0。")
    normalized = _optional_name(component_name, "component_name")
    if normalized:
        payload["component_name"] = normalized
    _log("set_dimension")
    return bridge.call_sw("/set_dimension", payload, MODEL_TIMEOUT)


@mcp.tool()
def set_component_pose(
    component_name: str,
    x_mm: float | None = None,
    y_mm: float | None = None,
    z_mm: float | None = None,
    rotation_x_deg: float = 0.0,
    rotation_y_deg: float = 0.0,
    rotation_z_deg: float = 0.0,
    rebuild: bool = True,
) -> dict[str, Any]:
    """设置未固定、无配合的独立零件在装配全局坐标中的原点位置与 Rz*Ry*Rx 顺序旋转。"""
    payload: dict[str, Any] = {
        "component_name": _text(component_name, "component_name"),
        "rotation_x_deg": _finite(rotation_x_deg, "rotation_x_deg"),
        "rotation_y_deg": _finite(rotation_y_deg, "rotation_y_deg"),
        "rotation_z_deg": _finite(rotation_z_deg, "rotation_z_deg"),
        "rebuild": bool(rebuild),
    }
    for key, value in (("x_mm", x_mm), ("y_mm", y_mm), ("z_mm", z_mm)):
        if value is not None:
            payload[key] = _finite(value, key)
    _log("set_component_pose")
    return bridge.call_sw("/set_component_pose", payload, MODEL_TIMEOUT)


@mcp.tool()
def check_model_rules(
    minimum_wall_mm: float = 0.0,
    minimum_hole_diameter_mm: float = 0.0,
    minimum_edge_distance_mm: float = 0.0,
    max_findings: int = 200,
) -> dict[str, Any]:
    """只读检查实体模型的最小壁厚提示、圆孔直径和孔边距；结果用于审查，不代表加工认证。"""
    if isinstance(max_findings, bool) or not isinstance(max_findings, int):
        raise ValueError("max_findings 必须是整数。")
    if not 1 <= max_findings <= 500:
        raise ValueError("max_findings 必须在 1 到 500 之间。")
    limits = {
        "minimum_wall_mm": _finite(minimum_wall_mm, "minimum_wall_mm"),
        "minimum_hole_diameter_mm": _finite(minimum_hole_diameter_mm, "minimum_hole_diameter_mm"),
        "minimum_edge_distance_mm": _finite(minimum_edge_distance_mm, "minimum_edge_distance_mm"),
    }
    if any(value < 0.0 for value in limits.values()):
        raise ValueError("规则阈值不能为负。")
    if all(value == 0.0 for value in limits.values()):
        raise ValueError("至少提供一个大于 0 的规则。")
    payload: dict[str, Any] = {**limits, "max_findings": max_findings}
    _log("check_model_rules")
    return bridge.call_sw("/check_model_rules", payload, MODEL_TIMEOUT)
