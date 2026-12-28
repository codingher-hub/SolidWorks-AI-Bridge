import math
from typing import Any

import bridge
from app import mcp
from bridge import MODEL_TIMEOUT, QUERY_TIMEOUT, _log

SIMULATION_TIMEOUT = 900.0
STRESS_COMPONENTS = {"von_mises", "sx", "sy", "sz", "txy", "txz", "tyz", "p1", "p2", "p3", "int", "tri"}
DISPLACEMENT_COMPONENTS = {"resultant", "ux", "uy", "uz"}
STRESS_LABELS = {
    "von_mises": "von Mises 等效应力",
    "sx": "SX 应力",
    "sy": "SY 应力",
    "sz": "SZ 应力",
    "txy": "TXY 应力",
    "txz": "TXZ 应力",
    "tyz": "TYZ 应力",
    "p1": "P1 主应力",
    "p2": "P2 主应力",
    "p3": "P3 主应力",
    "int": "应力强度",
    "tri": "Tresca 应力",
}
DISPLACEMENT_LABELS = {
    "resultant": "合位移",
    "ux": "X 向位移",
    "uy": "Y 向位移",
    "uz": "Z 向位移",
}
RESTRAINT_LABELS = {
    "fixed": "固定约束",
    "roller": "滚轮/滑动约束",
    "symmetric": "对称约束",
    "hinge": "铰接约束",
}


def _required_text(value: Any, field: str, limit: int = 160) -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    text = value.strip()
    if not text:
        raise ValueError(f"{field} 不能为空。")
    if len(text) > limit or any(char in text for char in "\r\n\t\x00"):
        raise ValueError(f"{field} 必须是 {limit} 个字符以内的单行文本。")
    return text


def _choice(value: Any, field: str, choices: set[str]) -> str:
    if not isinstance(value, str):
        raise ValueError(f"{field} 必须是字符串。")
    text = value.strip().lower()
    if text not in choices:
        raise ValueError(f"{field} 只支持 {'、'.join(sorted(choices))}。")
    return text


def _number(value: Any, field: str) -> float:
    if isinstance(value, bool):
        raise ValueError(f"{field} 必须是有限数。")
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{field} 必须是有限数。") from exc
    if not math.isfinite(number):
        raise ValueError(f"{field} 必须是有限数。")
    return number


def _face_ids(values: Any) -> list[int]:
    if not isinstance(values, list) or not 1 <= len(values) <= 100:
        raise ValueError("face_ids 必须包含 1 到 100 个面编号。")
    normalized: list[int] = []
    seen: set[int] = set()
    for value in values:
        if isinstance(value, bool) or not isinstance(value, int) or value < 1:
            raise ValueError("每个 face_id 必须是正整数。")
        if value in seen:
            raise ValueError("face_ids 不能包含重复编号。")
        seen.add(value)
        normalized.append(value)
    return normalized


def _display_number(value: Any) -> str:
    if isinstance(value, bool):
        return str(value)
    try:
        return f"{float(value):.3f}".rstrip("0").rstrip(".")
    except (TypeError, ValueError):
        return "未知"


def _global_force_components(
    force_x_n: Any,
    force_y_n: Any,
    force_z_n: Any,
) -> tuple[float, float, float]:
    for field, value in (
        ("force_x_n", force_x_n),
        ("force_y_n", force_y_n),
        ("force_z_n", force_z_n),
    ):
        if isinstance(value, str):
            raise ValueError(f"{field} 必须是有限数。")
    components = (
        _number(force_x_n, "force_x_n"),
        _number(force_y_n, "force_y_n"),
        _number(force_z_n, "force_z_n"),
    )
    if any(abs(value) > 1e12 for value in components):
        raise ValueError("force_x_n、force_y_n、force_z_n 的绝对值不能超过 1e12。")
    if all(value == 0.0 for value in components):
        raise ValueError("force_x_n、force_y_n、force_z_n 不能同时为 0。")
    return components


@mcp.tool()
def create_simulation_study(
    study_name: str = "Static 1",
    study_type: str = "static",
) -> str:
    """在活动零件中新建静力学仿真研究；目前仅支持 static。"""
    name = _required_text(study_name, "study_name")
    selected = _choice(study_type, "study_type", {"static"})
    payload = {"study_name": name, "study_type": selected}
    _log(f"create_simulation_study study_name={name} study_type={selected}")
    data = bridge.call_sw("/create_simulation_study", payload, MODEL_TIMEOUT)
    return f"已创建静力学研究“{data.get('study_name', name)}”。"


@mcp.tool()
def assign_simulation_material(
    study_name: str,
    material_name: str,
    library_path: str = "solidworks materials",
) -> str:
    """给研究中的实体分配 SolidWorks Simulation 材料库材料，并回读确认。"""
    study = _required_text(study_name, "study_name")
    material = _required_text(material_name, "material_name")
    library = _required_text(library_path, "library_path", 260)
    payload = {"study_name": study, "material_name": material, "library_path": library}
    _log(f"assign_simulation_material study_name={study} material_name={material}")
    data = bridge.call_sw("/assign_simulation_material", payload, MODEL_TIMEOUT)
    verified = data.get("verified_material_name", material)
    return f"已为研究“{data.get('study_name', study)}”分配仿真材料 {material}，核验材料为 {verified}。"


@mcp.tool()
def add_simulation_restraint(
    study_name: str,
    face_ids: list[int],
    restraint_type: str = "fixed",
) -> str:
    """使用最近一次扫描得到的面编号添加约束；支持 fixed、roller、symmetric、hinge，其中 roller 和 symmetric 适用于平面面，hinge 适用于圆柱面。"""
    study = _required_text(study_name, "study_name")
    selected = _choice(restraint_type, "restraint_type", set(RESTRAINT_LABELS))
    faces = _face_ids(face_ids)
    payload = {"study_name": study, "face_ids": faces, "restraint_type": selected}
    _log(f"add_simulation_restraint study_name={study} face_count={len(faces)} restraint_type={selected}")
    data = bridge.call_sw("/add_simulation_restraint", payload, MODEL_TIMEOUT)
    face_text = "、".join(str(value) for value in data.get("face_ids", faces))
    actual_type = data.get("restraint_type", selected)
    label = RESTRAINT_LABELS.get(actual_type, actual_type)
    return f"已在研究“{data.get('study_name', study)}”中为面 {face_text} 添加{label}。"


@mcp.tool()
def add_simulation_force(
    study_name: str,
    face_ids: list[int],
    magnitude_n: float,
    direction: str = "normal",
    reverse: bool = False,
) -> str:
    """使用最近一次扫描得到的面编号，沿面法向施加力；力值为牛顿。"""
    study = _required_text(study_name, "study_name")
    selected = _choice(direction, "direction", {"normal"})
    faces = _face_ids(face_ids)
    if not isinstance(reverse, bool):
        raise ValueError("reverse 必须是布尔值。")
    magnitude = _number(magnitude_n, "magnitude_n")
    if not 0.0 < magnitude <= 1e12:
        raise ValueError("magnitude_n 必须大于 0 且不超过 1e12。")
    payload = {
        "study_name": study,
        "face_ids": faces,
        "magnitude_n": magnitude,
        "direction": selected,
        "reverse": reverse,
    }
    _log(
        f"add_simulation_force study_name={study} face_count={len(faces)} "
        f"magnitude_n={magnitude:g} reverse={reverse}"
    )
    data = bridge.call_sw("/add_simulation_force", payload, MODEL_TIMEOUT)
    face_text = "、".join(str(value) for value in data.get("face_ids", faces))
    actual_reverse = data.get("reverse", reverse)
    reverse_text = "反向" if actual_reverse else ""
    return (
        f"已在研究“{data.get('study_name', study)}”中为面 {face_text} "
        f"沿面法向{reverse_text}施加 {_display_number(data.get('magnitude_n', magnitude))} N 的力。"
    )


@mcp.tool()
def add_simulation_global_force(
    study_name: str,
    face_ids: list[int],
    force_x_n: float = 0.0,
    force_y_n: float = 0.0,
    force_z_n: float = 0.0,
) -> str:
    """使用最近一次扫描得到的面编号，在模型全局坐标中施加 X、Y、Z 分力；单位牛顿，三分量不能同时为 0。"""
    study = _required_text(study_name, "study_name")
    faces = _face_ids(face_ids)
    force_x, force_y, force_z = _global_force_components(force_x_n, force_y_n, force_z_n)
    payload = {
        "study_name": study,
        "face_ids": faces,
        "force_x_n": force_x,
        "force_y_n": force_y,
        "force_z_n": force_z,
    }
    _log(
        f"add_simulation_global_force study_name={study} face_count={len(faces)} "
        f"force_x_n={force_x:g} force_y_n={force_y:g} force_z_n={force_z:g}"
    )
    data = bridge.call_sw("/add_simulation_global_force", payload, MODEL_TIMEOUT)
    face_text = "、".join(str(value) for value in data.get("face_ids", faces))
    actual_x = data.get("force_x_n", force_x)
    actual_y = data.get("force_y_n", force_y)
    actual_z = data.get("force_z_n", force_z)
    return (
        f"已在研究“{data.get('study_name', study)}”中为面 {face_text} "
        f"施加全局坐标分力：X {_display_number(actual_x)} N、"
        f"Y {_display_number(actual_y)} N、Z {_display_number(actual_z)} N。"
    )


@mcp.tool()
def add_simulation_pressure(
    study_name: str,
    face_ids: list[int],
    pressure_mpa: float,
    direction: str = "normal",
    reverse: bool = False,
) -> str:
    """使用最近一次扫描得到的面编号，沿面法向施加压力；压力值为 MPa。"""
    study = _required_text(study_name, "study_name")
    selected = _choice(direction, "direction", {"normal"})
    faces = _face_ids(face_ids)
    if not isinstance(reverse, bool):
        raise ValueError("reverse 必须是布尔值。")
    pressure = _number(pressure_mpa, "pressure_mpa")
    if not 0.0 < pressure <= 1e9:
        raise ValueError("pressure_mpa 必须大于 0 且不超过 1e9。")
    payload = {
        "study_name": study,
        "face_ids": faces,
        "pressure_mpa": pressure,
        "direction": selected,
        "reverse": reverse,
    }
    _log(
        f"add_simulation_pressure study_name={study} face_count={len(faces)} "
        f"pressure_mpa={pressure:g} reverse={reverse}"
    )
    data = bridge.call_sw("/add_simulation_pressure", payload, MODEL_TIMEOUT)
    face_text = "、".join(str(value) for value in data.get("face_ids", faces))
    actual_reverse = data.get("reverse", reverse)
    reverse_text = "反向" if actual_reverse else ""
    return (
        f"已在研究“{data.get('study_name', study)}”中为面 {face_text} "
        f"沿面法向{reverse_text}施加 {_display_number(data.get('pressure_mpa', pressure))} MPa 的压力。"
    )


@mcp.tool()
def create_simulation_mesh(
    study_name: str,
    element_size_mm: float = 0.0,
    tolerance_mm: float = 0.0,
) -> str:
    """为研究生成网格；尺寸单位为 mm，两个值都为 0 时自动决定，否则两者都必须大于 0。"""
    study = _required_text(study_name, "study_name")
    element_size = _number(element_size_mm, "element_size_mm")
    tolerance = _number(tolerance_mm, "tolerance_mm")
    if not 0.0 <= element_size <= 1e9 or not 0.0 <= tolerance <= 1e9:
        raise ValueError("element_size_mm 和 tolerance_mm 必须在 0 到 1e9 之间。")
    if (element_size == 0.0) != (tolerance == 0.0):
        raise ValueError("element_size_mm 和 tolerance_mm 必须同时为 0，或同时大于 0。")
    payload = {
        "study_name": study,
        "element_size_mm": element_size,
        "tolerance_mm": tolerance,
    }
    _log(f"create_simulation_mesh study_name={study} element_size_mm={element_size:g}")
    data = bridge.call_sw("/create_simulation_mesh", payload, MODEL_TIMEOUT)
    return (
        f"已为研究“{data.get('study_name', study)}”生成网格："
        f"{data.get('node_count', 0)} 个节点，{data.get('element_count', 0)} 个单元。"
    )


@mcp.tool()
def run_simulation_study(study_name: str) -> str:
    """求解指定研究；期间 SolidWorks 可能暂时无响应，大模型求解时间会更长。"""
    study = _required_text(study_name, "study_name")
    _log(f"run_simulation_study study_name={study}")
    data = bridge.call_sw("/run_simulation_study", {"study_name": study}, SIMULATION_TIMEOUT)
    return (
        f"研究“{data.get('study_name', study)}”求解完成，"
        f"求解代码 {data.get('solver_code')}，耗时 {data.get('elapsed_ms')} ms。"
    )


@mcp.tool()
def get_simulation_results(
    study_name: str,
    step: int = 1,
    stress_component: str = "von_mises",
    displacement_component: str = "resultant",
) -> str:
    """读取指定研究某一步的应力与位移极值，可选择应力和位移分量；默认返回 von Mises 等效应力和合位移。"""
    study = _required_text(study_name, "study_name")
    if isinstance(step, bool) or not isinstance(step, int) or step < 1:
        raise ValueError("step 必须是正整数。")
    stress = _choice(stress_component, "stress_component", STRESS_COMPONENTS)
    displacement = _choice(displacement_component, "displacement_component", DISPLACEMENT_COMPONENTS)
    payload = {
        "study_name": study,
        "step": step,
        "stress_component": stress,
        "displacement_component": displacement,
    }
    _log(
        f"get_simulation_results study_name={study} step={step} "
        f"stress_component={stress} displacement_component={displacement}"
    )
    data = bridge.call_sw("/get_simulation_results", payload, QUERY_TIMEOUT)
    stress_name = data.get("stress_component", stress)
    displacement_name = data.get("displacement_component", displacement)
    stress_min_value = data.get("min_stress_mpa")
    stress_max_value = data.get("max_stress_mpa")
    if stress_min_value is None:
        stress_min_value = data.get("min_von_mises_mpa")
    if stress_max_value is None:
        stress_max_value = data.get("max_von_mises_mpa")
    displacement_min_value = data.get("min_displacement_mm")
    displacement_max_value = data.get("max_displacement_mm")
    if displacement_min_value is None:
        displacement_min_value = data.get("min_resultant_displacement_mm")
    if displacement_max_value is None:
        displacement_max_value = data.get("max_resultant_displacement_mm")
    stress_label = STRESS_LABELS.get(stress_name, stress_name)
    displacement_label = DISPLACEMENT_LABELS.get(displacement_name, displacement_name)
    return (
        f"研究“{data.get('study_name', study)}”第 {data.get('step', step)} 步结果："
        f"{stress_label} {_display_number(stress_min_value)} 至 {_display_number(stress_max_value)} MPa，"
        f"{displacement_label} {_display_number(displacement_min_value)} 至 {_display_number(displacement_max_value)} mm，全局坐标。"
    )
