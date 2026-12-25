import math
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import server
from app import mcp


class DiagnosticsTests(unittest.TestCase):
    @patch("bridge.call_sw")
    def test_constraint_query_forwards_defaults(self, call_sw):
        call_sw.return_value = {"components": [], "mates": []}
        self.assertEqual(server.inspect_assembly_constraints(), call_sw.return_value)
        call_sw.assert_called_once_with(
            "/inspect_assembly_constraints",
            {"include_mates": True, "include_components": True},
            30.0,
        )

    @patch("bridge.call_sw")
    def test_dimension_query_omits_unset_component(self, call_sw):
        server.inspect_dimensions()
        server.inspect_dimensions(" part-1 ")
        self.assertEqual(call_sw.call_args_list[0].args[1], {})
        self.assertEqual(call_sw.call_args_list[1].args[1], {"component_name": "part-1"})

    @patch("bridge.call_sw")
    def test_set_dimension_units_in_payload(self, call_sw):
        server.set_dimension(" D1@Sketch1 ", 12.5, " part-1 ")
        call_sw.assert_called_once_with(
            "/set_dimension",
            {"dimension_name": "D1@Sketch1", "value": 12.5, "component_name": "part-1"},
            180.0,
        )

    def test_dimension_rejects_non_positive_and_nan(self):
        for value in (0.0, -0.5, math.inf, math.nan):
            with self.assertRaises(ValueError):
                server.set_dimension("D1@Sketch1", value)
        with self.assertRaises(ValueError):
            server.set_dimension(" ", 10.0)

    @patch("bridge.call_sw")
    def test_component_pose_keeps_only_explicit_lengths(self, call_sw):
        server.set_component_pose("part-1", y_mm=5.0, rotation_z_deg=90.0)
        call_sw.assert_called_once_with(
            "/set_component_pose",
            {
                "component_name": "part-1",
                "y_mm": 5.0,
                "rotation_x_deg": 0.0,
                "rotation_y_deg": 0.0,
                "rotation_z_deg": 90.0,
                "rebuild": True,
            },
            180.0,
        )

    def test_component_pose_rejects_invalid_input(self):
        with self.assertRaises(ValueError):
            server.set_component_pose("part-1", x_mm=float("nan"))
        with self.assertRaises(ValueError):
            server.set_component_pose(" ")

    @patch("bridge.call_sw")
    def test_check_model_rules_keeps_all_thresholds(self, call_sw):
        call_sw.return_value = {"findings": [], "certification": "none"}
        result = server.check_model_rules(2.0, 3.0, 4.0, 50)
        call_sw.assert_called_once_with(
            "/check_model_rules",
            {
                "minimum_wall_mm": 2.0,
                "minimum_hole_diameter_mm": 3.0,
                "minimum_edge_distance_mm": 4.0,
                "max_findings": 50,
            },
            180.0,
        )
        self.assertEqual(result["certification"], "none")

    def test_check_model_rules_requires_a_positive_threshold(self):
        for values in ((), (-1.0,), (1.0, math.inf), (1.0, math.nan)):
            with self.assertRaises(ValueError):
                server.check_model_rules(*values)
        for value in (0, 501, 2.5, True):
            with self.assertRaises(ValueError):
                server.check_model_rules(1.0, max_findings=value)

    def test_error_propagation_through_bridge(self):
        with patch("bridge.call_sw", side_effect=server.SolidWorksError("NO_ACTIVE_DOCUMENT", "没有活动文档")):
            with self.assertRaises(server.SolidWorksError):
                server.inspect_assembly_constraints()

    def test_diagnostics_registered_as_mcp_tools(self):
        registered = {
            "inspect_assembly_constraints",
            "inspect_dimensions",
            "set_dimension",
            "set_component_pose",
            "check_model_rules",
        }
        registered_tools = {tool.name for tool in mcp._tool_manager.list_tools()}
        self.assertTrue(registered.issubset(registered_tools))
