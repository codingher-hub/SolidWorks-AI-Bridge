import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class EngineeringToolTests(unittest.TestCase):
    @patch("bridge.call_sw")
    def test_reference_plane_uses_separate_units(self, call_sw):
        call_sw.return_value = {"feature_name": "Plane1"}
        server.create_reference_plane("axis", 45.0, 1)
        call_sw.assert_called_with("/create_reference_plane", {"kind": "axis", "base_plane_index": 1, "angle_deg": 45.0}, bridge.MODEL_TIMEOUT)

    @patch("bridge.call_sw")
    def test_reference_plane_offset_honors_reverse(self, call_sw):
        call_sw.return_value = {}
        server.create_reference_plane("offset", -112.5, reverse=True)
        call_sw.assert_called_with("/create_reference_plane", {"kind": "offset", "base_plane_index": 0, "offset_mm": -112.5, "reverse": True}, bridge.MODEL_TIMEOUT)

    def test_reference_plane_rejects_invalid_arguments(self):
        for args in (("scale", 2.0), ("offset", 0.0), ("offset", float("nan")), ("axis", 180.0), ("axis", -1.0)):
            with self.subTest(args=args), self.assertRaises(ValueError):
                server.create_reference_plane(*args)
        with self.assertRaises(ValueError):
            server.create_reference_plane("axis", 30.0, reverse=True)
        with self.assertRaises(ValueError):
            server.create_reference_plane("offset", 3.0, -1)
        with self.assertRaises(ValueError):
            server.create_reference_plane("offset", 3.0, 1.5)

    @patch("bridge.call_sw")
    def test_axis_is_strictly_one_source(self, call_sw):
        call_sw.return_value = {}
        server.create_reference_axis(edge_ids=[4, 9])
        call_sw.assert_called_with("/create_reference_axis", {"kind": "edge", "edge_ids": [4, 9]}, bridge.MODEL_TIMEOUT)
        server.create_reference_axis(face_id=11)
        call_sw.assert_called_with("/create_reference_axis", {"kind": "face", "face_id": 11}, bridge.MODEL_TIMEOUT)
        for args in ({}, {"edge_ids": []}, {"edge_ids": [0]}, {"edge_ids": [2, 2]}, {"edge_ids": [1, 2, 3]}, {"edge_ids": [2], "face_id": 4}, {"face_id": 0}):
            with self.subTest(args=args), self.assertRaises(ValueError):
                server.create_reference_axis(**args)

    @patch("bridge.call_sw")
    def test_reference_point_and_axis_provide_valid_payload(self, call_sw):
        call_sw.return_value = {}
        server.create_reference_point("origin")
        call_sw.assert_called_with("/create_reference_point", {"kind": "origin"}, bridge.MODEL_TIMEOUT)
        server.create_reference_point()
        call_sw.assert_called_with("/create_reference_point", {"kind": "center_of_mass"}, bridge.MODEL_TIMEOUT)
        with self.assertRaises(ValueError):
            server.create_reference_point("magic")

    @patch("bridge.call_sw")
    def test_coordinate_creation_and_transform(self, call_sw):
        call_sw.return_value = {}
        server.create_coordinate_system(1, -2, 3, [0, 0, 2], True)
        call_sw.assert_called_with("/create_coordinate_system", {
            "origin_x_mm": 1.0, "origin_y_mm": -2.0, "origin_z_mm": 3.0,
            "x_axis": [-0.0, -0.0, -2.0], "reverse_x": False,
        }, bridge.MODEL_TIMEOUT)
        server.transform_coordinates(1, 2, 3, "Fixture", True)
        call_sw.assert_called_with("/transform_coordinates", {
            "coordinate_system": "Fixture", "x_mm": 1.0, "y_mm": 2.0, "z_mm": 3.0, "to_global": True,
        }, bridge.QUERY_TIMEOUT)
        server.transform_coordinates(1, 2, 3, "Fixture", False)
        self.assertEqual(call_sw.call_args.args[1]["to_global"], False)
        for kwargs in ({"x_axis": [0, 0, 0]}, {"x_axis": [1, 2]}, {"x_axis": [1, True, 0]}, {"origin_x_mm": float("inf")}, {"reverse_x": "yes"}):
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.create_coordinate_system(**kwargs)
        with self.assertRaises(ValueError):
            server.transform_coordinates(1, 2, 3, "", False)
        with self.assertRaises(ValueError):
            server.transform_coordinates(1, float("nan"), 3)

    @patch("bridge.call_sw")
    def test_material_and_density_payloads(self, call_sw):
        call_sw.return_value = {}
        server.set_material("AISI 304", "custom.sldmat", "Machining", True)
        call_sw.assert_called_with("/set_material", {
            "material_id": "AISI 304", "material_database": "custom.sldmat",
            "configuration": "Machining", "apply_to_all_configurations": True,
        }, bridge.MODEL_TIMEOUT)
        server.inspect_geometry_properties("7850.25")
        call_sw.assert_called_with("/inspect_geometry_properties", {"density_kg_m3": "7850.25"}, bridge.QUERY_TIMEOUT)
        server.inspect_geometry_properties()
        call_sw.assert_called_with("/inspect_geometry_properties", {"density_kg_m3": ""}, bridge.QUERY_TIMEOUT)
        for density in (7850, {"value": 7850}, "nan", "inf", "0", "-20", "100001"):
            with self.subTest(density=density), self.assertRaises(ValueError):
                server.inspect_geometry_properties(density)
        with self.assertRaises(ValueError):
            server.set_material(" ")
        with self.assertRaises(ValueError):
            server.set_material("AISI 304", apply_to_all_configurations=1)

    @patch("bridge.call_sw")
    def test_feature_inspection_and_mutations(self, call_sw):
        call_sw.return_value = {}
        server.inspect_feature(" Cut-Extrude1 ")
        call_sw.assert_called_with("/inspect_feature", {"feature_name": "Cut-Extrude1"}, bridge.QUERY_TIMEOUT)
        server.rename_feature("Cut-Extrude1", "OilGallery")
        call_sw.assert_called_with("/rename_feature", {"feature_name": "Cut-Extrude1", "new_name": "OilGallery"}, bridge.MODEL_TIMEOUT)
        server.delete_feature("OilGallery")
        call_sw.assert_called_with("/delete_feature", {"feature_name": "OilGallery"}, bridge.MODEL_TIMEOUT)
        server.set_feature_state("OilGallery", True, "Light")
        call_sw.assert_called_with("/set_feature_state", {"feature_name": "OilGallery", "suppressed": True, "configuration": "Light"}, bridge.MODEL_TIMEOUT)
        server.set_feature_state("OilGallery", False)
        call_sw.assert_called_with("/set_feature_state", {"feature_name": "OilGallery", "suppressed": False, "configuration": ""}, bridge.MODEL_TIMEOUT)
        for action in (lambda: server.inspect_feature(""), lambda: server.rename_feature(" ", "a"), lambda: server.rename_feature("a", "a\nb"), lambda: server.delete_feature(""), lambda: server.set_feature_state("a", 0)):
            with self.assertRaises(ValueError):
                action()

    @patch("bridge.call_sw")
    def test_mate_inspection_and_edit(self, call_sw):
        call_sw.return_value = {}
        server.inspect_assembly_mates()
        call_sw.assert_called_with("/inspect_assembly_mates", {}, bridge.QUERY_TIMEOUT)
        server.edit_assembly_mate("Distance1", distance_mm=12.5)
        call_sw.assert_called_with("/edit_assembly_mate", {"mate_name": "Distance1", "distance_mm": 12.5}, bridge.MODEL_TIMEOUT)
        server.edit_assembly_mate("Angle3", angle_deg=90)
        call_sw.assert_called_with("/edit_assembly_mate", {"mate_name": "Angle3", "angle_deg": 90.0}, bridge.MODEL_TIMEOUT)
        for kwargs in ({}, {"distance_mm": 0}, {"angle_deg": -5}, {"angle_deg": 361}, {"distance_mm": float("nan")}, {"distance_mm": True}):
            with self.subTest(kwargs=kwargs), self.assertRaises(ValueError):
                server.edit_assembly_mate("Mate", **kwargs)
        with self.assertRaises(TypeError):
            server.edit_assembly_mate("Mate", set_flip=True)

    @patch("bridge.call_sw")
    def test_dimension_rename(self, call_sw):
        call_sw.return_value = {}
        server.rename_dimension("@Sketch1.D1@Part", "Bore_Diameter", "Shaft-1")
        call_sw.assert_called_with("/rename_dimension", {
            "dimension_name": "@Sketch1.D1@Part", "new_name": "Bore_Diameter", "component_name": "Shaft-1",
        }, bridge.MODEL_TIMEOUT)
        for new_name in ("", "1Diameter", "Dia meter", "Dia=1", "外径", "bad.Name"):
            with self.subTest(new_name=new_name), self.assertRaises(ValueError):
                server.rename_dimension("D1", new_name)

    @patch("bridge.call_sw")
    def test_configuration_lifecycle_payloads(self, call_sw):
        call_sw.return_value = {}
        server.inspect_configurations("Base.Part")
        call_sw.assert_called_with("/inspect_configurations", {"document_name": "Base.Part"}, bridge.QUERY_TIMEOUT)
        server.create_configuration("Light", "Default", "mass reduced", True)
        call_sw.assert_called_with("/create_configuration", {
            "name": "Light", "base_configuration": "Default", "comment": "mass reduced", "activate": True,
        }, bridge.MODEL_TIMEOUT)
        server.set_active_configuration("Light")
        call_sw.assert_called_with("/set_active_configuration", {"name": "Light"}, bridge.MODEL_TIMEOUT)
        server.delete_configuration("Heavy")
        call_sw.assert_called_with("/delete_configuration", {"name": "Heavy"}, bridge.MODEL_TIMEOUT)
        for action in (lambda: server.create_configuration(""), lambda: server.set_active_configuration(""), lambda: server.delete_configuration(" "), lambda: server.create_configuration("A", activate="no"), lambda: server.create_configuration("A", comment="x" * 401)):
            with self.assertRaises(ValueError):
                action()

    def test_engineering_tools_are_registered(self):
        tools = {tool.name: tool for tool in server.mcp._tool_manager.list_tools()}
        names = set(tools)
        expected = {
            "inspect_coordinate_systems", "create_reference_plane", "create_reference_axis",
            "create_reference_point", "create_coordinate_system", "transform_coordinates",
            "inspect_material", "set_material", "inspect_geometry_properties", "inspect_feature",
            "rename_feature", "delete_feature", "set_feature_state", "inspect_assembly_mates",
            "edit_assembly_mate", "rename_dimension", "inspect_configurations",
            "create_configuration", "set_active_configuration", "delete_configuration",
        }
        self.assertEqual(len(expected), 20)
        self.assertTrue(expected.issubset(names))
        properties_description = tools["inspect_geometry_properties"].description
        self.assertIn("惯性张量", properties_description)
        self.assertNotIn("主转动惯量", properties_description)


if __name__ == "__main__":
    unittest.main()
