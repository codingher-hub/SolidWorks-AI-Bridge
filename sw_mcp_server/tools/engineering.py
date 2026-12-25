import math
from typing import Any

import bridge
from app import mcp
from bridge import MODEL_TIMEOUT, QUERY_TIMEOUT, _log


def _required_text(value: str, field: str, limit: int = 160) -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    text = value.strip()
    if not text:
        raise ValueError(f"{field} 不能为空。")
    if len(text) > limit or any(char in text for char in "\r\n\t\x00"):
        raise ValueError(f"{field} 必须是 {limit} 个字符以内的单行文本。")
    return text


def _optional_text(value: str, field: str, limit: int = 160) -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    if len(value) > limit or any(char in value for char in "\r\t\x00"):
        raise ValueError(f"{field} 必须是 {limit} 个字符以内的文本，不能含制表符或空字符。")
    return value.strip()


def _number(value: float, field: str) -> float:
    if isinstance(value, bool):
        raise ValueError(f"{field} 必须是有限数。")
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{field} 必须是有限数。") from exc
    if not math.isfinite(number):
        raise ValueError(f"{field} 必须是有限数。")
    if abs(number) > 100000.0:
        raise ValueError(f"{field} 的绝对值不能超过 100000。")
    return number


def _choice(value: str, field: str, choices: set[str]) -> str:
    text = _required_text(value, field).lower()
    if text not in choices:
        raise ValueError(f"{field} 只支持 {'、'.join(sorted(choices))}。")
    return text


def _optional_configuration(value: str, field: str = "configuration") -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    text = value.strip()
    if len(text) > 100 or any(char in text for char in "\r\n\t\x00"):
        raise ValueError(f"{field} 必须是 100 个字符以内的单行文本。")
    return text


@mcp.tool()
def inspect_coordinate_systems(coordinate_system: str = "") -> dict[str, Any]:
    """读取当前模型的全局坐标、基准坐标系及可用零件坐标系和草图局部坐标系；坐标与方向轴相对于全局，单位 mm。"""
    name = _optional_text(coordinate_system, "coordinate_system")
    _log("inspect_coordinate_systems")
    return bridge.call_sw("/inspect_coordinate_systems", {"coordinate_system": name}, QUERY_TIMEOUT)


@mcp.tool()
def create_reference_plane(
    kind: str,
    value: float,
    base_plane_index: int = 0,
    reverse: bool = False,
) -> dict[str, Any]:
    """在零件中按基准面顺序（0 为第一个基准面）创建参考面：offset 使用偏移距离 mm；axis 使用绕所选基准面内参考轴的旋转角 deg，且不能反转。"""
    selected = _choice(kind, "kind", {"offset", "axis"})
    if isinstance(base_plane_index, bool) or not isinstance(base_plane_index, int) or base_plane_index < 0:
        raise ValueError("base_plane_index 必须是非负整数。")
    if not isinstance(reverse, bool):
        raise ValueError("reverse 必须是布尔值。")
    measurement = _number(value, "angle_deg" if selected == "axis" else "offset_mm")
    if selected == "axis":
        if not 0.0 < measurement < 180.0:
            raise ValueError("angle_deg 必须严格大于 0 且小于 180。")
        if reverse:
            raise ValueError("axis 模式不支持 reverse，请调整旋转方向。")
        payload = {"kind": selected, "base_plane_index": base_plane_index, "angle_deg": measurement}
    else:
        if measurement == 0.0:
            raise ValueError("offset_mm 不能为 0。")
        payload = {"kind": selected, "base_plane_index": base_plane_index, "offset_mm": measurement, "reverse": reverse}
    _log(f"create_reference_plane kind={selected} base_plane_index={base_plane_index}")
    return bridge.call_sw("/create_reference_plane", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_reference_axis(
    edge_ids: list[int] | None = None,
    face_id: int | None = None,
) -> dict[str, Any]:
    """在零件中以 1~2 条已缓存直线边，或一个已缓存的圆柱面创建基准轴；face_id 与 edge_ids 二选一，不能混用。"""
    if (edge_ids is None) == (face_id is None):
        raise ValueError("请只提供 edge_ids 或 face_id 其中一个。")
    if face_id is not None:
        if isinstance(face_id, bool) or not isinstance(face_id, int) or face_id < 1:
            raise ValueError("face_id 必须是正整数。")
        payload = {"kind": "face", "face_id": face_id}
    else:
        if not isinstance(edge_ids, list) or not 1 <= len(edge_ids) <= 2:
            raise ValueError("edge_ids 必须包含 1 或 2 个边编号。")
        if any(isinstance(edge_id, bool) or not isinstance(edge_id, int) or edge_id < 1 for edge_id in edge_ids):
            raise ValueError("每个 edge_id 必须是正整数。")
        if len(set(edge_ids)) != len(edge_ids):
            raise ValueError("edge_ids 不能重复。")
        payload = {"kind": "edge", "edge_ids": edge_ids}
    _log("create_reference_axis")
    return bridge.call_sw("/create_reference_axis", payload, MODEL_TIMEOUT)


@mcp.tool()
def create_reference_point(kind: str = "center_of_mass") -> dict[str, Any]:
    """在零件中创建实际质心参考点，或以全局原点创建参考点；kind 仅支持 center_of_mass 和 origin。"""
    selected = _choice(kind, "kind", {"center_of_mass", "origin"})
    _log(f"create_reference_point kind={selected}")
    return bridge.call_sw("/create_reference_point", {"kind": selected}, MODEL_TIMEOUT)


@mcp.tool()
def create_coordinate_system(
    origin_x_mm: float = 0.0,
    origin_y_mm: float = 0.0,
    origin_z_mm: float = 0.0,
    x_axis: list[float] | None = None,
    reverse_x: bool = False,
) -> dict[str, Any]:
    """在零件中以全局坐标中的原点位置（mm）创建坐标系；x_axis 是全局方向分量，reverse_x 将其反向。"""
    if x_axis is not None and (not isinstance(x_axis, list) or len(x_axis) != 3):
        raise ValueError("x_axis 必须包含三个有限的方向分量。")
    if not isinstance(reverse_x, bool):
        raise ValueError("reverse_x 必须是布尔值。")
    direction = [1.0, 0.0, 0.0] if x_axis is None else [_number(value, "x_axis") for value in x_axis]
    if not any(direction):
        raise ValueError("x_axis 不能为零向量。")
    if reverse_x:
        direction = [-value for value in direction]
    payload = {
        "origin_x_mm": _number(origin_x_mm, "origin_x_mm"),
        "origin_y_mm": _number(origin_y_mm, "origin_y_mm"),
        "origin_z_mm": _number(origin_z_mm, "origin_z_mm"),
        "x_axis": direction,
        "reverse_x": False,
    }
    _log("create_coordinate_system")
    return bridge.call_sw("/create_coordinate_system", payload, MODEL_TIMEOUT)


@mcp.tool()
def transform_coordinates(
    x_mm: float,
    y_mm: float,
    z_mm: float,
    coordinate_system: str = "",
    to_global: bool = True,
) -> dict[str, Any]:
    """在零件自定义坐标系和全局坐标之间转换点，输入和结果均为 mm；to_global=True 时输入属于指定坐标系，否则输出属于该坐标系。"""
    if not isinstance(to_global, bool):
        raise ValueError("to_global 必须是布尔值。")
    name = _required_text(coordinate_system, "coordinate_system") if not to_global else _optional_text(coordinate_system, "coordinate_system")
    if not to_global and not name:
        raise ValueError("从全局转换到自定义坐标时，coordinate_system 不能为空。")
    payload = {
        "coordinate_system": name,
        "x_mm": _number(x_mm, "x_mm"),
        "y_mm": _number(y_mm, "y_mm"),
        "z_mm": _number(z_mm, "z_mm"),
        "to_global": to_global,
    }
    _log("transform_coordinates")
    return bridge.call_sw("/transform_coordinates", payload, QUERY_TIMEOUT)


@mcp.tool()
def inspect_material(configuration: str = "") -> dict[str, Any]:
    """读取零件指定配置或当前配置的材料标识、材料库及实体材料覆盖。"""
    _log("inspect_material")
    return bridge.call_sw("/inspect_material", {"configuration": _optional_configuration(configuration)}, QUERY_TIMEOUT)


@mcp.tool()
def set_material(
    material_id: str,
    material_database: str = "",
    configuration: str = "",
    apply_to_all_configurations: bool = False,
) -> dict[str, Any]:
    """给零件指定配置设置材料，material_id 必须是该材料库中的实际标识；database 留空用 SolidWorks 默认材料库，并回读验证。"""
    if not isinstance(apply_to_all_configurations, bool):
        raise ValueError("apply_to_all_configurations 必须是布尔值。")
    payload = {
        "material_id": _required_text(material_id, "material_id"),
        "material_database": _optional_text(material_database, "material_database", 256),
        "configuration": _optional_configuration(configuration),
        "apply_to_all_configurations": apply_to_all_configurations,
    }
    _log(f"set_material material_id={payload['material_id']}")
    return bridge.call_sw("/set_material", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_geometry_properties(density_kg_m3: str = "") -> dict[str, Any]:
    """读取当前零件各实体真实质量属性：体积 mm³、表面积 mm²、质量 kg、全局质心及绕全局轴的质心惯性张量。密度留空取材料；可用 kg/m³ 字符串只作本次计算覆盖，不改文件材料。"""
    if not isinstance(density_kg_m3, str):
        raise ValueError("density_kg_m3 必须是以 kg/m³ 为单位的数值字符串，留空表示读取材料密度。")
    density = density_kg_m3.strip()
    if density:
        parsed = _number(float(density), "density_kg_m3")
        if not 0.0 < parsed <= 100000.0:
            raise ValueError("density_kg_m3 必须大于 0 且不超过 100000。")
    _log("inspect_geometry_properties")
    return bridge.call_sw("/inspect_geometry_properties", {"density_kg_m3": density}, QUERY_TIMEOUT)


@mcp.tool()
def inspect_feature(feature_name: str) -> dict[str, Any]:
    """读取指定顶层特征的名称、类型、压缩状态及是否存在定义对象，不保证每个定义都可编辑。"""
    payload = {"feature_name": _required_text(feature_name, "feature_name")}
    _log("inspect_feature")
    return bridge.call_sw("/inspect_feature", payload, QUERY_TIMEOUT)


@mcp.tool()
def rename_feature(feature_name: str, new_name: str) -> dict[str, Any]:
    """按当前顶层特征名重命名，随后重建并检查新名；不支持仅凭模糊描述匹配特征。"""
    payload = {
        "feature_name": _required_text(feature_name, "feature_name"),
        "new_name": _required_text(new_name, "new_name", 100),
    }
    _log("rename_feature")
    return bridge.call_sw("/rename_feature", payload, MODEL_TIMEOUT)


@mcp.tool()
def delete_feature(feature_name: str) -> dict[str, Any]:
    """删除当前零件中指定的顶层特征并重建；不用于装配体，属于模型改动，可能无法撤销，请先保存或撤销。"""
    _log("delete_feature")
    return bridge.call_sw("/delete_feature", {"feature_name": _required_text(feature_name, "feature_name")}, MODEL_TIMEOUT)


@mcp.tool()
def set_feature_state(feature_name: str, suppressed: bool, configuration: str = "") -> dict[str, Any]:
    """压缩或解除压缩当前零件的顶层特征；configuration 留空只改当前配置，填名称仅改指定配置并回读。"""
    if not isinstance(suppressed, bool):
        raise ValueError("suppressed 必须是布尔值。")
    payload = {
        "feature_name": _required_text(feature_name, "feature_name"),
        "suppressed": suppressed,
        "configuration": _optional_configuration(configuration),
    }
    _log("set_feature_state")
    return bridge.call_sw("/set_feature_state", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_assembly_mates() -> dict[str, Any]:
    """列出当前装配体各组件引用的真实配合名、类型、压缩和翻转状态，及距离 mm 或角度 deg；结果名称用作 edit_assembly_mate。"""
    _log("inspect_assembly_mates")
    return bridge.call_sw("/inspect_assembly_mates", {}, QUERY_TIMEOUT)


@mcp.tool()
def edit_assembly_mate(
    mate_name: str,
    distance_mm: float | None = None,
    angle_deg: float | None = None,
) -> dict[str, Any]:
    """通过 inspect_assembly_mates 返回的配合名修改距离（mm，必须大于 0）或角度（deg，0~360），重新求解并回读；不支持翻转。"""
    payload: dict[str, Any] = {"mate_name": _required_text(mate_name, "mate_name")}
    if distance_mm is None and angle_deg is None:
        raise ValueError("请提供 distance_mm 或 angle_deg。")
    if distance_mm is not None:
        value = _number(distance_mm, "distance_mm")
        if value <= 0.0:
            raise ValueError("distance_mm 必须大于 0。")
        payload["distance_mm"] = value
    if angle_deg is not None:
        value = _number(angle_deg, "angle_deg")
        if not 0.0 < value <= 360.0:
            raise ValueError("angle_deg 必须大于 0 且不超过 360。")
        payload["angle_deg"] = value
    _log("edit_assembly_mate")
    return bridge.call_sw("/edit_assembly_mate", payload, MODEL_TIMEOUT)


@mcp.tool()
def rename_dimension(dimension_name: str, new_name: str, component_name: str = "") -> dict[str, Any]:
    """把模型驱动尺寸重命名为字母开头、仅含字母数字和下划线的单行名称；使用 inspect_dimensions 返回的完整名称，可指定装配组件。"""
    new = _required_text(new_name, "new_name", 64)
    if not (new[0].isalpha() and new.replace("_", "1").isalnum() and new.isascii()):
        raise ValueError("new_name 必须以英文字母开头，仅含 ASCII 字母、数字和下划线。")
    payload = {
        "dimension_name": _required_text(dimension_name, "dimension_name", 255),
        "new_name": new,
        "component_name": _optional_text(component_name, "component_name"),
    }
    _log("rename_dimension")
    return bridge.call_sw("/rename_dimension", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_configurations(document_name: str = "") -> dict[str, Any]:
    """列出当前零件或装配体，或指定已打开零件／装配体的配置名称、活动项、备注；不列工程图，也不算质量属性。"""
    payload = {"document_name": _optional_text(document_name, "document_name")}
    _log("inspect_configurations")
    return bridge.call_sw("/inspect_configurations", payload, QUERY_TIMEOUT)


@mcp.tool()
def create_configuration(
    name: str,
    base_configuration: str = "",
    comment: str = "",
    activate: bool = False,
) -> dict[str, Any]:
    """在零件中基于指定或当前配置创建非活动配置；可指定活动状态和备注，并回读确认创建成功。"""
    if not isinstance(activate, bool):
        raise ValueError("activate 必须是布尔值。")
    comment_text = _optional_text(comment, "comment", 400)
    payload = {
        "name": _required_text(name, "name", 100),
        "base_configuration": _optional_configuration(base_configuration, "base_configuration"),
        "comment": comment_text,
        "activate": activate,
    }
    _log(f"create_configuration name={payload['name']}")
    return bridge.call_sw("/create_configuration", payload, MODEL_TIMEOUT)


@mcp.tool()
def set_active_configuration(name: str) -> dict[str, Any]:
    """将当前文档活动配置切换到指定配置并重建，完成后重新读取拓扑。"""
    payload = {"name": _required_text(name, "name", 100)}
    _log("set_active_configuration")
    return bridge.call_sw("/set_active_configuration", payload, MODEL_TIMEOUT)


@mcp.tool()
def delete_configuration(name: str) -> dict[str, Any]:
    """从当前零件删除非活动的指定配置并检查已移除；至少保留一项配置，请不要删除仍在使用的配置。"""
    payload = {"name": _required_text(name, "name", 100)}
    _log("delete_configuration")
    return bridge.call_sw("/delete_configuration", payload, MODEL_TIMEOUT)
