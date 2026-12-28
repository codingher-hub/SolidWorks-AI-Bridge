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
            {
                "study_name": "Case A",
                "face_ids": [7],
                "magnitude_n": 10000.0,
                "direction": "normal",
                "reverse": False,
            },
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("10000 N", text)

        call_sw.return_value = {
            "study_name": "Case A",
            "face_ids": [7],
            "magnitude_n": 10000.0,
            "direction": "normal",
            "reverse": True,
            "applied": True,
        }
        text = server.add_simulation_force("Case A", [7], 10000, reverse=True)
        call_sw.assert_called_with(
            "/add_simulation_force",
            {
                "study_name": "Case A",
                "face_ids": [7],
                "magnitude_n": 10000.0,
                "direction": "normal",
                "reverse": True,
            },
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("反向", text)

    @patch("bridge.call_sw")
    def test_global_force_payloads_and_readable_text(self, call_sw):
        cases = (
            ((-1000, 0, 0), (-1000.0, 0.0, 0.0), ("X -1000 N", "Y 0 N", "Z 0 N")),
            ((0, 500, 0), (0.0, 500.0, 0.0), ("X 0 N", "Y 500 N", "Z 0 N")),
            ((0, 0, -300), (0.0, 0.0, -300.0), ("X 0 N", "Y 0 N", "Z -300 N")),
            ((-1000, 500, 250), (-1000.0, 500.0, 250.0), ("X -1000 N", "Y 500 N", "Z 250 N")),
        )
        for arguments, expected, snippets in cases:
            with self.subTest(arguments=arguments):
                call_sw.return_value = {
                    "study_name": "Case A",
                    "force_index": 2,
                    "face_ids": [7],
                    "force_x_n": expected[0],
                    "force_y_n": expected[1],
                    "force_z_n": expected[2],
                    "coordinate_system": "global",
                    "applied": True,
                }
                text = server.add_simulation_global_force("Case A", [7], *arguments)
                call_sw.assert_called_with(
                    "/add_simulation_global_force",
                    {
                        "study_name": "Case A",
                        "face_ids": [7],
                        "force_x_n": expected[0],
                        "force_y_n": expected[1],
                        "force_z_n": expected[2],
                    },
                    bridge.MODEL_TIMEOUT,
                )
                self.assertIn("Case A", text)
                self.assertIn("7", text)
                self.assertIn("全局坐标", text)
                for snippet in snippets:
                    self.assertIn(snippet, text)

    @patch("bridge.call_sw")
    def test_restraint_types_payloads_and_labels(self, call_sw):
        for restraint_type, label in (
            ("roller", "滚轮/滑动约束"),
            ("symmetric", "对称约束"),
            ("hinge", "铰接约束"),
        ):
            with self.subTest(restraint_type=restraint_type):
                call_sw.return_value = {
                    "study_name": "Case A",
                    "face_ids": [2],
                    "restraint_type": restraint_type,
                    "applied": True,
                }
                text = server.add_simulation_restraint("Case A", [2], restraint_type)
                call_sw.assert_called_with(
                    "/add_simulation_restraint",
                    {"study_name": "Case A", "face_ids": [2], "restraint_type": restraint_type},
                    bridge.MODEL_TIMEOUT,
                )
                self.assertIn(label, text)

        call_sw.return_value = {
            "study_name": "Case A",
            "face_ids": [2],
            "restraint_type": "roller",
            "applied": True,
        }
        text = server.add_simulation_restraint(" Case A ", [2], " Roller ")
        call_sw.assert_called_with(
            "/add_simulation_restraint",
            {"study_name": "Case A", "face_ids": [2], "restraint_type": "roller"},
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("滚轮/滑动约束", text)

    @patch("bridge.call_sw")
    def test_pressure_payloads_and_readable_text(self, call_sw):
        call_sw.return_value = {
            "study_name": "Case A",
            "pressure_index": 2,
            "face_ids": [3],
            "pressure_mpa": 5.0,
            "direction": "normal",
            "reverse": False,
            "applied": True,
        }
        text = server.add_simulation_pressure(" Case A ", [3], 5)
        call_sw.assert_called_with(
            "/add_simulation_pressure",
            {
                "study_name": "Case A",
                "face_ids": [3],
                "pressure_mpa": 5.0,
                "direction": "normal",
                "reverse": False,
            },
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("Case A", text)
        self.assertIn("5 MPa", text)
        self.assertNotIn("反向", text)

        call_sw.return_value = {
            "study_name": "Case A",
            "pressure_index": 3,
            "face_ids": [3, 8],
            "pressure_mpa": 2.5,
            "direction": "normal",
            "reverse": True,
            "applied": True,
        }
        text = server.add_simulation_pressure("Case A", [3, 8], 2.5, reverse=True)
        call_sw.assert_called_with(
            "/add_simulation_pressure",
            {
                "study_name": "Case A",
                "face_ids": [3, 8],
                "pressure_mpa": 2.5,
                "direction": "normal",
                "reverse": True,
            },
            bridge.MODEL_TIMEOUT,
        )
        self.assertIn("3、8", text)
        self.assertIn("2.5 MPa", text)
        self.assertIn("反向", text)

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
            {
                "study_name": "Case A",
                "step": 2,
                "stress_component": "von_mises",
                "displacement_component": "resultant",
            },
            bridge.QUERY_TIMEOUT,
        )
        self.assertIn("25.681", text)
        self.assertIn("67.139 MPa", text)
        self.assertIn("0.025 mm", text)
        self.assertIn("全局坐标", text)

    @patch("bridge.call_sw")
    def test_result_components_and_generic_fields(self, call_sw):
        call_sw.return_value = {
            "study_name": "Case A",
            "step": 1,
            "step_count": 1,
            "stress_component": "sx",
            "min_stress_mpa": 42.59,
            "max_stress_mpa": 81.589,
            "displacement_component": "ux",
            "min_displacement_mm": 0.0,
            "max_displacement_mm": 0.024893,
        }
        text = server.get_simulation_results("Case A", 1, "SX", "UX")
        call_sw.assert_called_with(
            "/get_simulation_results",
            {
                "study_name": "Case A",
                "step": 1,
                "stress_component": "sx",
                "displacement_component": "ux",
            },
            bridge.QUERY_TIMEOUT,
        )
        self.assertIn("SX 应力", text)
        self.assertIn("81.589 MPa", text)
        self.assertIn("X 向位移", text)
        self.assertIn("0.025 mm", text)

        for stress_component in simulation.STRESS_COMPONENTS:
            call_sw.return_value = {
                "study_name": "Case A",
                "stress_component": stress_component,
                "min_stress_mpa": 1.0,
                "max_stress_mpa": 2.0,
                "displacement_component": "resultant",
                "min_displacement_mm": 0.0,
                "max_displacement_mm": 0.1,
            }
            server.get_simulation_results("Case A", stress_component=stress_component)
            self.assertEqual(stress_component, call_sw.call_args.args[1]["stress_component"])

        for displacement_component in simulation.DISPLACEMENT_COMPONENTS:
            call_sw.return_value = {
                "study_name": "Case A",
                "stress_component": "von_mises",
                "min_stress_mpa": 1.0,
                "max_stress_mpa": 2.0,
                "displacement_component": displacement_component,
                "min_displacement_mm": 0.0,
                "max_displacement_mm": 0.1,
            }
            server.get_simulation_results("Case A", displacement_component=displacement_component)
            self.assertEqual(displacement_component, call_sw.call_args.args[1]["displacement_component"])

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
        for restraint_type in ("", "pinned", "reference", "immovable", "hinge_type", 1, None):
            with self.subTest(restraint_type=restraint_type), self.assertRaises(ValueError):
                server.add_simulation_restraint("Case", [1], restraint_type)

        for magnitude in (0, -1, float("nan"), float("inf"), 1e12 + 1, True):
            with self.subTest(magnitude=magnitude), self.assertRaises(ValueError):
                server.add_simulation_force("Case", [1], magnitude)
        with self.assertRaises(ValueError):
            server.add_simulation_force("Case", [1], 100, "global")
        for reverse in (1, 0, "yes", "no", None):
            with self.subTest(reverse=reverse), self.assertRaises(ValueError):
                server.add_simulation_force("Case", [1], 100, reverse=reverse)

        for name in ("", "   ", "bad\nname", "bad\tname", None, 123):
            with self.subTest(global_force_name=name), self.assertRaises(ValueError):
                server.add_simulation_global_force(name, [1], 100)
        for face_ids in ([], [0], [-1], [True], [1.0], [1, 1], list(range(1, 102)), "1"):
            with self.subTest(global_force_face_ids=face_ids), self.assertRaises(ValueError):
                server.add_simulation_global_force("Case", face_ids, 100)
        for components in (
            (0, 0, 0),
            (float("nan"), 0, 0),
            (float("inf"), 0, 0),
            (0, float("-inf"), 0),
            (1e12 + 1, 0, 0),
            (0, -1e12 - 1, 0),
            (0, 0, 1e12 + 1),
            (True, 0, 0),
            ("1", 0, 0),
            (None, 0, 0),
        ):
            with self.subTest(global_force_components=components), self.assertRaises(ValueError):
                server.add_simulation_global_force("Case", [1], *components)

        for name in ("", "   ", "bad\nname", "bad\tname", None, 123):
            with self.subTest(pressure_name=name), self.assertRaises(ValueError):
                server.add_simulation_pressure(name, [1], 5)
        for face_ids in ([], [0], [-1], [True], [1.0], [1, 1], list(range(1, 102)), "1"):
            with self.subTest(pressure_face_ids=face_ids), self.assertRaises(ValueError):
                server.add_simulation_pressure("Case", face_ids, 5)
        for pressure in (
            0,
            -1,
            float("nan"),
            float("inf"),
            float("-inf"),
            1e9 + 1,
            True,
            "bad",
            [],
            None,
        ):
            with self.subTest(pressure=pressure), self.assertRaises(ValueError):
                server.add_simulation_pressure("Case", [1], pressure)
        for direction in ("global", "", 1, None):
            with self.subTest(pressure_direction=direction), self.assertRaises(ValueError):
                server.add_simulation_pressure("Case", [1], 5, direction)
        for reverse in (1, 0, "true", "false", None):
            with self.subTest(pressure_reverse=reverse), self.assertRaises(ValueError):
                server.add_simulation_pressure("Case", [1], 5, reverse=reverse)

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
        for stress_component in ("", "principal", 1, None):
            with self.subTest(stress_component=stress_component), self.assertRaises(ValueError):
                server.get_simulation_results("Case", stress_component=stress_component)
        for displacement_component in ("", "radial", 1, None):
            with self.subTest(displacement_component=displacement_component), self.assertRaises(ValueError):
                server.get_simulation_results("Case", displacement_component=displacement_component)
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

        call_sw.side_effect = server.SolidWorksError("SIMULATION_UNAVAILABLE", "Simulation 不可用")
        with self.assertRaises(server.SolidWorksError) as restraint_error:
            server.add_simulation_restraint("Case", [1], "roller")
        self.assertEqual("SIMULATION_UNAVAILABLE", restraint_error.exception.code)

        call_sw.side_effect = server.SolidWorksError("SIMULATION_SETUP_FAILED", "约束失败")
        with self.assertRaises(server.SolidWorksError) as symmetric_error:
            server.add_simulation_restraint("Case", [1], "symmetric")
        self.assertEqual("SIMULATION_SETUP_FAILED", symmetric_error.exception.code)

        call_sw.side_effect = server.SolidWorksError("SIMULATION_SETUP_FAILED", "全局力失败")
        with self.assertRaises(server.SolidWorksError) as global_force_error:
            server.add_simulation_global_force("Case", [1], -1000, 0, 0)
        self.assertEqual("SIMULATION_SETUP_FAILED", global_force_error.exception.code)

        call_sw.side_effect = server.SolidWorksError("SIMULATION_UNAVAILABLE", "Simulation 不可用")
        with self.assertRaises(server.SolidWorksError) as pressure_error:
            server.add_simulation_pressure("Case", [1], 5)
        self.assertEqual("SIMULATION_UNAVAILABLE", pressure_error.exception.code)

    def test_simulation_tools_are_registered(self):
        names = {tool.name for tool in server.mcp._tool_manager.list_tools()}
        expected = {
            "create_simulation_study",
            "assign_simulation_material",
            "add_simulation_restraint",
            "add_simulation_force",
            "add_simulation_global_force",
            "add_simulation_pressure",
            "create_simulation_mesh",
            "run_simulation_study",
            "get_simulation_results",
        }
        self.assertTrue(expected.issubset(names))


if __name__ == "__main__":
    unittest.main()
