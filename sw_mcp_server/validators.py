import math

MAX_DIMENSION_MM = 100000.0
MAX_STEPS = 20


def _ensure_finite(value: float, name: str) -> float:
    try:
        number = float(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} 必须是有限数。") from exc
    if not math.isfinite(number):
        raise ValueError(f"{name} 必须是有限数。")
    return number

def _ensure_positive(value: float, name: str, maximum: float = MAX_DIMENSION_MM) -> float:
    number = _ensure_finite(value, name)
    if number <= 0:
        raise ValueError(f"{name} 必须大于 0。")
    if number > maximum:
        raise ValueError(f"{name} 不能超过 {maximum:g} mm。")
    return number

def _ensure_non_negative(value: float, name: str, maximum: float = MAX_DIMENSION_MM) -> float:
    number = _ensure_finite(value, name)
    if number < 0:
        raise ValueError(f"{name} 不能小于 0。")
    if number > maximum:
        raise ValueError(f"{name} 不能超过 {maximum:g} mm。")
    return number

def _ensure_face_id(value: int) -> int:
    face_id = int(value)
    if face_id < 1:
        raise ValueError("face_id 必须是正整数。")
    return face_id

def _ensure_edge_ids(values: list[int]) -> list[int]:
    if not isinstance(values, list) or not 1 <= len(values) <= 50:
        raise ValueError("edge_ids 必须是包含 1 到 50 个边编号的列表。")

    normalized: list[int] = []
    seen: set[int] = set()
    for value in values:
        edge_id = int(value)
        if edge_id < 1:
            raise ValueError("edge_id 必须是正整数。")
        if edge_id in seen:
            raise ValueError("edge_ids 中不能有重复编号。")
        seen.add(edge_id)
        normalized.append(edge_id)

    return normalized

def _ensure_holes(holes: list[dict[str, float]]) -> list[dict[str, float]]:
    if not isinstance(holes, list) or not 1 <= len(holes) <= 50:
        raise ValueError("holes 必须是包含 1 到 50 个孔心的列表。")

    normalized: list[dict[str, float]] = []
    for index, hole in enumerate(holes):
        if not isinstance(hole, dict):
            raise ValueError(f"holes[{index}] 必须是包含 x_mm、y_mm、z_mm 的对象。")
        normalized.append(
            {
                "x_mm": _ensure_finite(hole.get("x_mm"), f"holes[{index}].x_mm"),
                "y_mm": _ensure_finite(hole.get("y_mm"), f"holes[{index}].y_mm"),
                "z_mm": _ensure_finite(hole.get("z_mm"), f"holes[{index}].z_mm"),
            }
        )

    return normalized

def _ensure_feature_names(values: list[str]) -> list[str]:
    if not isinstance(values, list) or not 1 <= len(values) <= 20:
        raise ValueError("feature_names 必须是包含 1 到 20 个特征名的列表。")

    normalized: list[str] = []
    seen: set[str] = set()
    for value in values:
        name = str(value).strip()
        if not name:
            raise ValueError("feature_names 中不能有空特征名。")
        if name in seen:
            raise ValueError("feature_names 中不能有重复特征名。")
        seen.add(name)
        normalized.append(name)

    return normalized

def _ensure_component_names(
    values: list[str] | None,
    required: bool = True,
) -> list[str]:
    if values is None or len(values) == 0:
        if required:
            raise ValueError("component_names 不能为空。")
        return []
    if not isinstance(values, list) or len(values) > 50:
        raise ValueError("component_names 必须是 0 到 50 个零部件名的列表。")

    normalized: list[str] = []
    seen: set[str] = set()
    for value in values:
        name = str(value).strip()
        if not name:
            raise ValueError("component_names 中不能有空名称。")
        if name in seen:
            raise ValueError("component_names 中不能有重复名称。")
        seen.add(name)
        normalized.append(name)

    return normalized

def _ensure_pattern_count(value: int, name: str = "count") -> int:
    try:
        count = int(value)
    except (TypeError, ValueError) as exc:
        raise ValueError(f"{name} 必须是整数。") from exc
    if count < 2 or count > 1000:
        raise ValueError(f"{name} 必须是 2 到 1000 之间的整数。")
    return count

def _ensure_plane_index(value: int) -> int:
    index = int(value)
    if index < 0 or index > 2:
        raise ValueError("plane_index 只能是 0、1、2。")
    return index

def _ensure_sketch_name(value: str) -> str:
    name = str(value).strip()
    if not name:
        raise ValueError("sketch_name 不能为空。")
    return name

def _ensure_face_ids(values: list[int]) -> list[int]:
    if not isinstance(values, list) or len(values) > 50:
        raise ValueError("face_ids 必须是 0 到 50 个面编号的列表。")

    normalized: list[int] = []
    seen: set[int] = set()
    for value in values:
        face_id = int(value)
        if face_id < 1:
            raise ValueError("face_id 必须是正整数。")
        if face_id in seen:
            raise ValueError("face_ids 中不能有重复编号。")
        seen.add(face_id)
        normalized.append(face_id)

    return normalized
