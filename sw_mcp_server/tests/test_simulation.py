import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server
from tools import simulation


class SimulationToolTests(unittest.TestCase):
    @patch("bridge.call_sw")
    def test_create_study_and_assign_material(self, call_sw):
        call_sw.return_value = {"study_name": "Static Case", "study_type": "static", "created": True}
        text = server.create_simulation_study(" Static Case ", "static")
        call_sw.assert_called_with(
            "/create_simulation_study",
            {"study_name": "Static Case", "study_type": "static"},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("Static Case", text)

        call_sw.return_value = {
            "study_name": "Static Case",
            "material_name": "AISI 1020",
            "library_path": "solidworks materials",
            "applied": True,
            "verified_material_name": "AISI 1020",
        }
        text = server.assign_simulation_material("Static Case", "AISI 1020")
        call_sw.assert_called_with(
            "/assign_simulation_material",
            {"study_name": "Static Case", "material_name": "AISI 1020", "library_path": "solidworks materials"},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("AISI 1020", text)

    @patch("bridge.call_sw")
    def test_restraint_and_force_payloads(self, call_sw):
        call_sw.return_value = {"study_name": "Case A", "face_ids": [2, 5], "applied": True}
        text = server.add_simulation_restraint("Case A", [2, 5])
        call_sw.assert_called_with(
            "/add_simulation_restraint",
            {"study_name": "Case A", "face_ids": [2, 5], "restraint_type": "fixed"},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("固定约束", text)

        call_sw.return_value = {
            "study_name": "Case A",
            "face_ids": [7],
            "magnitude_n": 10000.0,
            "direction": "normal",
            "applied": True,
        }
        text = server.add_simulation_force("Case A", [7], 10000)
        call_sw.assert_called_with(
            "/add_simulation_force",
            {"study_name": "Case A", "face_ids": [7], "magnitude_n": 10000.0, "direction": "normal"},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("10000 N", text)

    @patch("bridge.call_sw")
    def test_mesh_auto_and_custom(self, call_sw):
        call_sw.return_value = {
            "study_name": "Case A",
            "mesh_created": True,
            "node_count": 11897,
            "element_count": 7462,
        }
        text = server.create_simulation_mesh("Case A")
        call_sw.assert_called_with(
            "/create_simulation_mesh",
            {"study_name": "Case A", "element_size_mm": 0.0, "tolerance_mm": 0.0},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("7462", text)

        server.create_simulation_mesh("Case A", 2.5, 0.25)
        call_sw.assert_called_with(
            "/create_simulation_mesh",
            {"study_name": "Case A", "element_size_mm": 2.5, "tolerance_mm": 0.25},
            bridge.MODEL_TIMEOUT,
        )

    @patch("bridge.call_sw")
    def test_run_uses_long_timeout(self, call_sw):
        call_sw.return_value = {"study_name": "Case A", "solved": True, "solver_code": 0, "elapsed_ms": 1234}
        text = server.run_simulation_study("Case A")
        call_sw.assert_called_with(
            "/run_simulation_study",
            {"study_name": "Case A"},
            simulation.SIMULATION_TIMEOUT,
        )
        self.assertEqual(900.0, simulation.SIMULATION_TIMEOUT)
        self.assertIn("1234 ms", text)

    @patch("bridge.call_sw")
    def test_results_payload_and_readable_text(self, call_sw):
        call_sw.return_value = {
            "study_name": "Case A",
            "step": 2,
            "step_count": 3,
            "min_von_mises_mpa": 25.681,
            "max_von_mises_mpa": 67.139,
            "min_resultant_displacement_mm": 0.0,
            "max_resultant_displacement_mm": 0.024906,
            "stress_unit": "MPa",
            "displacement_unit": "mm",
            "coordinate_system": "global",
        }
        text = server.get_simulation_results("Case A", 2)
        call_sw.assert_called_with(
            "/get_simulation_results",
            {"study_name": "Case A", "step": 2},
            bridge.QUERY_TIMEOUT,
        )
        self.assertIn("25.681", text)
        self.assertIn("67.139 MPa", text)
        self.assertIn("0.025 mm", text)
        self.assertIn("全局坐标", text)

    @patch("bridge.call_sw")
    def test_invalid_arguments_are_rejected_before_http(self, call_sw):
        for name in ("", "   ", "bad\nname", "bad\tname", None, 123):
            with self.subTest(name=name), self.assertRaises(ValueError):
                server.create_simulation_study(name)
        with self.assertRaises(ValueError):
            server.create_simulation_study("Case", "frequency")

        for face_ids in ([], [0], [-1], [True], [1.0], [1, 1], list(range(1, 102)), "1"):
            with self.subTest(face_ids=face_ids), self.assertRaises(ValueError):
                server.add_simulation_restraint("Case", face_ids)
        with self.assertRaises(ValueError):
            server.add_simulation_restraint("Case", [1], "pinned")

        for magnitude in (0, -1, float("nan"), float("inf"), 1e12 + 1, True):
            with self.subTest(magnitude=magnitude), self.assertRaises(ValueError):
                server.add_simulation_force("Case", [1], magnitude)
        with self.assertRaises(ValueError):
            server.add_simulation_force("Case", [1], 100, "global")

        for element_size, tolerance in (
            (0.0, 1.0),
            (1.0, 0.0),
            (-1.0, 0.0),
            (0.0, -1.0),
            (float("nan"), 1.0),
            (float("inf"), 1.0),
            (1e9 + 1, 1.0),
        ):
            with self.subTest(element_size=element_size, tolerance=tolerance), self.assertRaises(ValueError):
                server.create_simulation_mesh("Case", element_size, tolerance)

        for step in (0, -1, 1.5, True, "1"):
            with self.subTest(step=step), self.assertRaises(ValueError):
                server.get_simulation_results("Case", step)
        call_sw.assert_not_called()

    @patch("bridge.call_sw")
    def test_bridge_errors_propagate(self, call_sw):
        call_sw.side_effect = server.SolidWorksError("SIMULATION_SOLVE_FAILED", "求解失败")
        with self.assertRaises(server.SolidWorksError) as solve_error:
            server.run_simulation_study("Case")
        self.assertEqual("SIMULATION_SOLVE_FAILED", solve_error.exception.code)

        with self.assertRaises(server.SolidWorksError) as result_error:
            server.get_simulation_results("Case")
        self.assertEqual("SIMULATION_SOLVE_FAILED", result_error.exception.code)

    def test_simulation_tools_are_registered(self):
        names = {tool.name for tool in server.mcp._tool_manager.list_tools()}
        expected = {
            "create_simulation_study",
            "assign_simulation_material",
            "add_simulation_restraint",
            "add_simulation_force",
            "create_simulation_mesh",
            "run_simulation_study",
            "get_simulation_results",
        }
        self.assertTrue(expected.issubset(names))


if __name__ == "__main__":
    unittest.main()
