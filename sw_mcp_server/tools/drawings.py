from pathlib import PureWindowsPath
from typing import Any

import bridge
from app import mcp
from bridge import MODEL_TIMEOUT, QUERY_TIMEOUT, _log
from validators import _ensure_finite, _ensure_positive

_ORIENTS = {"front", "back", "top", "bottom", "left", "right", "isometric"}
_LAYOUTS = {"three_views", "isometric", "projective"}
_FORMATS = {"part": {"step", "stp", "stl"}, "assembly": {"step", "stp"}, "drawing": {"pdf", "dxf"}}


def _choice(value: Any, choices: set[str], name: str) -> str:
    selected = str(value).strip().lower()
    if selected not in choices:
        raise ValueError(f"{name} 只支持 {'、'.join(sorted(choices))}。")
    return selected


def _optional_name(value: str | None, name: str) -> str:
    selected = (value or "").strip()
    if "\r" in selected or "\n" in selected:
        raise ValueError(f"{name} 不能包含换行。")
    if len(selected) > 200:
        raise ValueError(f"{name} 不能超过 200 个字符。")
    return selected


def _absolute_path(value: str | None, name: str, extension: str = "", must_exist: bool = False) -> str:
    path = str(value or "").strip()
    if not path or "\x00" in path:
        raise ValueError(f"{name} 不能为空，并且必须是 Windows 绝对路径。")
    parsed = PureWindowsPath(path)
    if not parsed.drive or not path.startswith(("\\\\", parsed.drive)) or path.startswith("\\\\?\\"):
        raise ValueError(f"{name} 必须是带盘符或 UNC 根的绝对路径。")
    suffix = parsed.suffix.lower()
    if extension and suffix != extension:
        raise ValueError(f"{name} 的扩展名必须是 {extension}。")
    if must_exist and suffix not in {".sldprt", ".sldasm"}:
        raise ValueError(f"{name} 必须是已保存的 .sldprt 或 .sldasm 文件。")
    return path


@mcp.tool()
def create_drawing_views(
    model_path: str = "",
    projection: str = "first_angle",
    scale_numerator: float = 1.0,
    scale_denominator: float = 1.0,
    layout: str = "three_views",
    view_orientation: str = "front",
    view_x_mm: float = 0.0,
    view_y_mm: float = 0.0,
) -> dict[str, Any]:
    """在活动工程图生成视图，可指定比例；无图纸时新建。默认创建第一角三视图。指定模型路径需先保存。"""
    chosen_layout = _choice(layout, _LAYOUTS, "layout")
    chosen_projection = _choice(projection, {"first_angle", "third_angle"}, "projection")
    chosen_orientation = _choice(view_orientation, _ORIENTS, "view_orientation")
    numerator = _ensure_positive(scale_numerator, "scale_numerator", 10000.0)
    denominator = _ensure_positive(scale_denominator, "scale_denominator", 10000.0)
    x = _ensure_finite(view_x_mm, "view_x_mm")
    y = _ensure_finite(view_y_mm, "view_y_mm")
    if abs(x) > 10000 or abs(y) > 10000:
        raise ValueError("视图位置必须在 ±10000 mm 内。")
    path = _absolute_path(model_path, "model_path", must_exist=True) if model_path else ""
    payload = {"model_path": path, "projection": chosen_projection, "scale_numerator": numerator,
               "scale_denominator": denominator, "layout": chosen_layout, "view_orientation": chosen_orientation,
               "view_x_mm": x, "view_y_mm": y}
    _log(f"create_drawing_views layout={chosen_layout} orientation={chosen_orientation}")
    return bridge.call_sw("/create_drawing_views", payload, MODEL_TIMEOUT)


@mcp.tool()
def inspect_drawing(view_name: str = "") -> dict[str, Any]:
    """读取当前工程图的图纸名、比例、毫米尺寸、视图名和 BOM。有 view_name 时只查看该视图。"""
    name = _optional_name(view_name, "view_name")
    _log(f"inspect_drawing view_name={name}")
    return bridge.call_sw("/inspect_drawing", {"view_name": name}, QUERY_TIMEOUT)


@mcp.tool()
def insert_drawing_dimensions(
    view_name: str,
    option: int = 0,
    insert_model_annotations: bool = False,
) -> dict[str, Any]:
    """把模型已有尺寸插入指定工程图视图；可追加模型标记。工程图备注请用 insert_drawing_annotation。"""
    name = _optional_name(view_name, "view_name")
    if not name:
        raise ValueError("view_name 不能为空，请先调用 inspect_drawing。")
    if isinstance(option, bool) or not isinstance(option, int) or not 0 <= option <= 3:
        raise ValueError("option 必须是 0、1、2 或 3。")
    payload = {"view_name": name, "option": option, "insert_dimension_items": True,
               "insert_model_annotations": bool(insert_model_annotations), "include_notes": True, "include_balloons": True}
    _log(f"insert_drawing_dimensions view_name={name} option={option}")
    return bridge.call_sw("/insert_drawing_dimensions", payload, MODEL_TIMEOUT)


@mcp.tool()
def insert_drawing_annotation(
    text: str,
    x_mm: float = 10.0,
    y_mm: float = 10.0,
    height_mm: float = 5.0,
    angle_deg: float = 0.0,
    view_name: str = "",
    sheet_name: str = "",
    kind: str = "note",
    balloon_style: str = "circular",
) -> dict[str, Any]:
    """在图纸自由添加备注，或给工程图视图加 BOM 球标。位置和字高用毫米；球标需指定 view_name。"""
    value = str(text).strip()
    if not value or len(value) > 2000:
        raise ValueError("text 长度必须在 1 到 2000 个字符之间。")
    category = _choice(kind, {"note", "balloon"}, "kind")
    shape = _choice(balloon_style, {"circular", "square", "triangle", "hexagon"}, "balloon_style")
    view = _optional_name(view_name, "view_name")
    sheet = _optional_name(sheet_name, "sheet_name")
    if category == "balloon" and not view:
        raise ValueError("创建球标必须提供 view_name，可先调用 inspect_drawing。")
    x = _ensure_finite(x_mm, "x_mm")
    y = _ensure_finite(y_mm, "y_mm")
    if abs(x) > 10000 or abs(y) > 10000:
        raise ValueError("图纸定位必须在 ±10000 mm 内。")
    height = _ensure_positive(height_mm, "height_mm", 50.0)
    angle = _ensure_finite(angle_deg, "angle_deg")
    if abs(angle) > 360:
        raise ValueError("angle_deg 必须在 -360 到 360 之间。")
    payload = {"text": value, "x_mm": x, "y_mm": y, "height_mm": height,
               "angle_deg": angle, "view_name": view, "sheet_name": sheet, "kind": category, "balloon_style": shape}
    _log(f"insert_drawing_annotation kind={category} view_name={view}")
    return bridge.call_sw("/insert_drawing_annotation", payload, MODEL_TIMEOUT)


@mcp.tool()
def add_bom(
    view_name: str,
    x_mm: float = 20.0,
    y_mm: float = 20.0,
    sheet_name: str = "",
    table_anchor: int = 0,
    detail_level: str = "parts_only",
    include_hidden_components: bool = False,
    bom_template: str = "",
) -> dict[str, Any]:
    """在包含装配体视图的工程图插入关联 BOM；明细级别支持 parts_only、top_level、indented。"""
    view = _optional_name(view_name, "view_name")
    if not view:
        raise ValueError("view_name 不能为空，请先扫描工程图。")
    sheet = _optional_name(sheet_name, "sheet_name")
    level = _choice(detail_level, {"parts_only", "top_level", "indented"}, "detail_level")
    template = _absolute_path(bom_template, "bom_template", ".sldbomtbt") if bom_template else ""
    if isinstance(table_anchor, bool) or not isinstance(table_anchor, int) or not 0 <= table_anchor <= 3:
        raise ValueError("table_anchor 必须是 0、1、2 或 3。")
    x = _ensure_finite(x_mm, "x_mm")
    y = _ensure_finite(y_mm, "y_mm")
    if abs(x) > 10000 or abs(y) > 10000:
        raise ValueError("图纸定位必须在 ±10000 mm 内。")
    payload = {"view_name": view, "sheet_name": sheet, "x_mm": x, "y_mm": y,
               "table_anchor": table_anchor, "detail_level": level, "include_hidden_components": bool(include_hidden_components),
               "bom_template": template, "keep_linked": True}
    _log(f"add_bom view_name={view} detail_level={level}")
    return bridge.call_sw("/add_bom", payload, MODEL_TIMEOUT)


@mcp.tool()
def add_bom_balloons(
    view_name: str = "",
    sheet_name: str = "",
    layout: str = "square",
    style: str = "circular",
    upper_text: str = "item_number",
    start_number: int = 1,
    ignore_same_item: bool = True,
) -> dict[str, Any]:
    """为已有 BOM 和装配体视图自动布置球标；没有指定 view_name 时使用首张明细表对应视图。"""
    view = _optional_name(view_name, "view_name")
    sheet = _optional_name(sheet_name, "sheet_name")
    layout_name = _choice(layout, {"square", "circle", "top", "bottom", "left", "right"}, "layout")
    shape = _choice(style, {"circular", "square", "triangle", "hexagon"}, "style")
    text = _choice(upper_text, {"item_number", "quantity", "part_number", "custom"}, "upper_text")
    if isinstance(start_number, bool) or not isinstance(start_number, int) or not 1 <= start_number <= 10000:
        raise ValueError("start_number 必须在 1 到 10000 之间。")
    payload = {"view_name": view, "sheet_name": sheet, "layout": layout_name, "style": shape,
               "upper_text": text, "start_number": start_number, "ignore_same_item": bool(ignore_same_item),
               "magnetic_line": False}
    _log(f"add_bom_balloons view_name={view} style={shape}")
    return bridge.call_sw("/add_bom_balloons", payload, MODEL_TIMEOUT)


@mcp.tool()
def export_manufacturing(
    target: str,
    format: str,
    output_path: str,
    overwrite: bool = False,
    export_as_single_body: bool = False,
) -> dict[str, Any]:
    """导出工程交付文件：活动零件出 STEP 或 STL，装配体出 STEP，工程图出 PDF 或 DXF；不覆盖原文件。"""
    category = _choice(target, set(_FORMATS), "target")
    file_type = _choice(format, _FORMATS[category], "format")
    canonical = "step" if file_type == "stp" else file_type
    path = _absolute_path(output_path, "output_path", "." + canonical)
    payload = {"target": category, "format": canonical, "output_path": path,
               "overwrite": bool(overwrite), "export_as_single_body": bool(export_as_single_body)}
    _log(f"export_manufacturing target={category} format={canonical}")
    return bridge.call_sw("/export_manufacturing", payload, MODEL_TIMEOUT)


@mcp.tool()
def export_drawing_dxf(output_path: str, overwrite: bool = False) -> dict[str, Any]:
    """把当前工程图导出为同目录或指定目录里的 DXF；不修改图纸源文件。"""
    path = _absolute_path(output_path, "output_path", ".dxf")
    _log(f"export_drawing_dxf output_path={path}")
    return bridge.call_sw("/export_drawing_dxf", {"output_path": path, "overwrite": bool(overwrite)}, MODEL_TIMEOUT)
