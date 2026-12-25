import math
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import server
from app import mcp


class DrawingToolTests(unittest.TestCase):
    @patch("bridge.call_sw")
    def test_create_views_forwards_mm_and_defaults(self, call_sw):
        call_sw.return_value = {"view_count": 3}
        result = server.create_drawing_views(view_x_mm=125.0, view_y_mm=-40.5)
        self.assertEqual(result, {"view_count": 3})
        call_sw.assert_called_once_with(
            "/create_drawing_views",
            {
                "model_path": "",
                "projection": "first_angle",
                "scale_numerator": 1.0,
                "scale_denominator": 1.0,
                "layout": "three_views",
                "view_orientation": "front",
                "view_x_mm": 125.0,
                "view_y_mm": -40.5,
            },
            180.0,
        )

    @patch("bridge.call_sw")
    def test_create_views_accepts_saved_model_and_third_angle(self, call_sw):
        server.create_drawing_views(
            model_path=r"C:\Models\shaft.sldprt",
            projection="third_angle",
            scale_numerator=2,
            scale_denominator=3,
            layout="isometric",
            view_orientation="isometric",
        )
        payload = call_sw.call_args.args[1]
        self.assertEqual(payload["model_path"], r"C:\Models\shaft.sldprt")
        self.assertEqual(payload["projection"], "third_angle")
        self.assertEqual(payload["layout"], "isometric")
        self.assertEqual(payload["scale_numerator"], 2.0)
        self.assertEqual(payload["scale_denominator"], 3.0)

    def test_create_views_rejects_bad_options_and_model_paths(self):
        invalid = [
            {"layout": "section"},
            {"layout": "detail"},
            {"projection": "orthographic"},
            {"view_orientation": "rear"},
            {"scale_numerator": 0},
            {"scale_denominator": -1},
            {"layout": "projected"},
            {"scale_numerator": math.nan},
            {"scale_denominator": math.inf},
            {"view_x_mm": math.inf},
            {"view_y_mm": 10001},
            {"model_path": "relative.sldprt"},
            {"model_path": r"C:\Models\drawing.slddrw"},
            {"model_path": r"\Models\part.sldprt"},
        ]
        for kwargs in invalid:
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.create_drawing_views(**kwargs)

    @patch("bridge.call_sw")
    def test_inspect_drawing_forwards_name_and_omits_default(self, call_sw):
        server.inspect_drawing()
        server.inspect_drawing(" Drawing View1 ")
        self.assertEqual(call_sw.call_args_list[0].args, ("/inspect_drawing", {"view_name": ""}, 30.0))
        self.assertEqual(call_sw.call_args_list[1].args, ("/inspect_drawing", {"view_name": "Drawing View1"}, 30.0))
        for value in ("bad\nname", "a" * 201):
            with self.assertRaises(ValueError):
                server.inspect_drawing(value)

    @patch("bridge.call_sw")
    def test_insert_dimensions_forwards_view_and_option(self, call_sw):
        server.insert_drawing_dimensions(" Drawing View2 ", option=2, insert_model_annotations=True)
        call_sw.assert_called_once_with(
            "/insert_drawing_dimensions",
            {
                "view_name": "Drawing View2",
                "option": 2,
                "insert_dimension_items": True,
                "insert_model_annotations": True,
                "include_notes": True,
                "include_balloons": True,
            },
            180.0,
        )
        for view, option in (("", 0), (" ", 0), ("View", -1), ("View", 4), ("View", True), ("View", 1.5)):
            with self.subTest(view=view, option=option), self.assertRaises(ValueError):
                server.insert_drawing_dimensions(view, option=option)

    @patch("bridge.call_sw")
    def test_note_keeps_mm_and_degrees(self, call_sw):
        server.insert_drawing_annotation("  表面处理   ", x_mm=125.0, y_mm=20.5, height_mm=3.5, angle_deg=45.0)
        call_sw.assert_called_once_with(
            "/insert_drawing_annotation",
            {
                "text": "表面处理",
                "x_mm": 125.0,
                "y_mm": 20.5,
                "height_mm": 3.5,
                "angle_deg": 45.0,
                "view_name": "",
                "sheet_name": "",
                "kind": "note",
                "balloon_style": "circular",
            },
            180.0,
        )

    @patch("bridge.call_sw")
    def test_balloon_forwards_view_and_style(self, call_sw):
        server.insert_drawing_annotation("1", view_name=" Drawing View1 ", kind="balloon", balloon_style="hexagon")
        payload = call_sw.call_args.args[1]
        self.assertEqual(payload["kind"], "balloon")
        self.assertEqual(payload["view_name"], "Drawing View1")
        self.assertEqual(payload["balloon_style"], "hexagon")

    def test_annotation_rejects_invalid_inputs(self):
        invalid = [
            {"text": ""},
            {"text": "x" * 2001},
            {"text": "1", "kind": "balloon"},
            {"text": "1", "view_name": "View1", "kind": "arrow"},
            {"text": "1", "balloon_style": "diamond"},
            {"text": "1", "height_mm": 0},
            {"text": "1", "height_mm": 50.1},
            {"text": "1", "angle_deg": math.nan},
            {"text": "1", "angle_deg": 361},
            {"text": "1", "x_mm": 10001},
            {"text": "1", "sheet_name": "bad\nname"},
        ]
        for kwargs in invalid:
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.insert_drawing_annotation(**kwargs)

    @patch("bridge.call_sw")
    def test_add_bom_keeps_mm_and_template(self, call_sw):
        server.add_bom(" Drawing View1 ", x_mm=150.0, y_mm=35.0, detail_level="indented", include_hidden_components=True, bom_template=r"D:\Templates\parts.sldbomtbt")
        call_sw.assert_called_once_with(
            "/add_bom",
            {
                "view_name": "Drawing View1",
                "sheet_name": "",
                "x_mm": 150.0,
                "y_mm": 35.0,
                "table_anchor": 0,
                "detail_level": "indented",
                "include_hidden_components": True,
                "bom_template": r"D:\Templates\parts.sldbomtbt",
                "keep_linked": True,
            },
            180.0,
        )

    def test_add_bom_rejects_invalid_inputs(self):
        invalid = [
            {"view_name": ""},
            {"view_name": "View1", "detail_level": "all"},
            {"view_name": "View1", "table_anchor": -1},
            {"view_name": "View1", "table_anchor": 4},
            {"view_name": "View1", "table_anchor": True},
            {"view_name": "View1", "x_mm": 10001},
            {"view_name": "View1", "y_mm": math.inf},
            {"view_name": "View1", "bom_template": "parts.sldbomtbt"},
            {"view_name": "View1", "bom_template": r"C:\parts.xls"},
        ]
        for kwargs in invalid:
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.add_bom(**kwargs)

    @patch("bridge.call_sw")
    def test_auto_balloons_forwards_defaults_and_options(self, call_sw):
        server.add_bom_balloons()
        call_sw.assert_called_once_with(
            "/add_bom_balloons",
            {
                "view_name": "",
                "sheet_name": "",
                "layout": "square",
                "style": "circular",
                "upper_text": "item_number",
                "start_number": 1,
                "ignore_same_item": True,
                "magnetic_line": False,
            },
            180.0,
        )
        server.add_bom_balloons("View1", layout="bottom", style="hexagon", upper_text="quantity", start_number=10, ignore_same_item=False)
        payload = call_sw.call_args.args[1]
        self.assertEqual((payload["layout"], payload["style"], payload["upper_text"]), ("bottom", "hexagon", "quantity"))
        self.assertEqual((payload["start_number"], payload["ignore_same_item"]), (10, False))

    def test_auto_balloons_rejects_invalid_inputs(self):
        invalid = [
            {"layout": "diagonal"},
            {"style": "diamond"},
            {"upper_text": "show_all"},
            {"start_number": 0},
            {"start_number": 10001},
            {"start_number": True},
            {"view_name": "bad\nname"},
        ]
        for kwargs in invalid:
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.add_bom_balloons(**kwargs)

    @patch("bridge.call_sw")
    def test_export_routes_target_and_normalizes_step_extension(self, call_sw):
        cases = [
            ("part", "step", ".step"),
            ("part", "stp", ".step"),
            ("part", "stl", ".stl"),
            ("assembly", "step", ".step"),
            ("assembly", "stp", ".step"),
            ("drawing", "pdf", ".pdf"),
            ("drawing", "dxf", ".dxf"),
        ]
        for index, (target, file_format, extension) in enumerate(cases):
            with self.subTest(target=target, file_format=file_format):
                path = f"D:\\Exports\\delivery-{index}{extension}"
                server.export_manufacturing(target, file_format, path)
                payload = call_sw.call_args.args[1]
                self.assertEqual(call_sw.call_args.args[0], "/export_manufacturing")
                self.assertEqual(call_sw.call_args.args[2], 180.0)
                self.assertEqual(payload["target"], target)
                self.assertEqual(payload["format"], file_format.lower().replace("stp", "step"))
                self.assertEqual(payload["output_path"], path)
                self.assertFalse(payload["overwrite"])
                self.assertFalse(payload["export_as_single_body"])

    def test_export_rejects_incompatible_pairs_and_invalid_paths(self):
        invalid = [
            ("assembly", "stl", r"D:\Exports\delivery.stl"),
            ("drawing", "step", r"D:\Exports\delivery.step"),
            ("part", "pdf", r"D:\Exports\delivery.pdf"),
            ("part", "step", r"D:\Exports\delivery.stl"),
            ("part", "step", r"delivery.step"),
            ("part", "step", r"\\?\C:\Exports\delivery.step"),
            ("unknown", "step", r"D:\Exports\delivery.step"),
        ]
        for target, file_format, path in invalid:
            with self.subTest(target=target, file_format=file_format, path=path), self.assertRaises(ValueError):
                server.export_manufacturing(target, file_format, path)

    @patch("bridge.call_sw")
    def test_export_drawing_dxf_forwards_path_and_overwrite(self, call_sw):
        server.export_drawing_dxf(r"C:\Exports\drawing.dxf", overwrite=True)
        call_sw.assert_called_once_with(
            "/export_drawing_dxf",
            {"output_path": r"C:\Exports\drawing.dxf", "overwrite": True},
            180.0,
        )
        with self.assertRaises(ValueError):
            server.export_drawing_dxf(r"C:\Exports\drawing.pdf")

    @patch("bridge.call_sw")
    def test_three_view_layouts_and_scale_forwarded(self, call_sw):
        for layout in ("three_views", "isometric", "projective"):
            for projection in ("first_angle", "third_angle"):
                with self.subTest(layout=layout, projection=projection):
                    server.create_drawing_views(layout=layout, projection=projection, scale_numerator=2, scale_denominator=1)
                    payload = call_sw.call_args.args[1]
                    self.assertEqual(payload["layout"], layout)
                    self.assertEqual(payload["projection"], projection)
                    self.assertEqual(payload["scale_numerator"], 2)
                    self.assertEqual(payload["scale_denominator"], 1)

    @patch("bridge.call_sw")
    def test_every_drawing_tool_propagates_bridge_errors(self, call_sw):
        call_sw.side_effect = server.SolidWorksError("UNSUPPORTED_DOCUMENT", "当前不是工程图。")
        calls = [
            lambda: server.create_drawing_views(),
            lambda: server.inspect_drawing(),
            lambda: server.insert_drawing_dimensions("View1"),
            lambda: server.insert_drawing_annotation("note"),
            lambda: server.add_bom("View1"),
            lambda: server.add_bom_balloons(),
            lambda: server.export_manufacturing("drawing", "pdf", r"D:\Exports\drawing.pdf"),
            lambda: server.export_drawing_dxf(r"C:\Exports\drawing.dxf"),
        ]
        for call in calls:
            with self.subTest(call=call), self.assertRaises(server.SolidWorksError):
                call()
        self.assertEqual(call_sw.call_count, len(calls))

    def test_drawing_tools_are_registered(self):
        tools = {tool.name for tool in mcp._tool_manager.list_tools()}
        expected = {
            "create_drawing_views",
            "inspect_drawing",
            "insert_drawing_dimensions",
            "insert_drawing_annotation",
            "add_bom",
            "add_bom_balloons",
            "export_manufacturing",
            "export_drawing_dxf",
        }
        self.assertTrue(expected.issubset(tools))


if __name__ == "__main__":
    unittest.main()
