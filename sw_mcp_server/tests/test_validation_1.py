import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class ValidationTestsPart1(unittest.TestCase):
            def test_positive_value(self):
                self.assertEqual(server._ensure_positive(10, "length_mm"), 10.0)

            def test_positive_rejects_zero(self):
                with self.assertRaises(ValueError):
                    server._ensure_positive(0, "length_mm")

            def test_finite_rejects_nan(self):
                with self.assertRaises(ValueError):
                    server._ensure_finite(float("nan"), "center_x_mm")

            def test_face_id_rejects_zero(self):
                with self.assertRaises(ValueError):
                    server._ensure_face_id(0)

            def test_edge_ids_reject_duplicates(self):
                with self.assertRaises(ValueError):
                    server._ensure_edge_ids([1, 1])

            def test_edge_ids_reject_empty(self):
                with self.assertRaises(ValueError):
                    server._ensure_edge_ids([])

            def test_holes_reject_empty(self):
                with self.assertRaises(ValueError):
                    server._ensure_holes([])

            def test_counterbore_rejects_smaller_counterbore(self):
                with self.assertRaises(ValueError):
                    server.cut_counterbore_holes_on_face(
                        1,
                        6.6,
                        6.0,
                        5.0,
                        [{"x_mm": 0, "y_mm": 10, "z_mm": 0}],
                    )

            def test_non_negative_accepts_zero(self):
                self.assertEqual(server._ensure_non_negative(0, "corner_radius_mm"), 0.0)

            def test_cut_circles_requires_depth_for_blind_hole(self):
                with self.assertRaises(ValueError):
                    server.cut_circles_on_face(
                        1,
                        8.0,
                        [{"x_mm": 0, "y_mm": 10, "z_mm": 0}],
                        through_all=False,
                        depth_mm=0.0,
                    )

            def test_spur_gear_rejects_invalid_teeth(self):
                with self.assertRaises(ValueError):
                    server.create_spur_gear(2.0, 5.5, 20.0, 20.0, 10.0)

            def test_spur_gear_rejects_invalid_pressure_angle(self):
                with self.assertRaises(ValueError):
                    server.create_spur_gear(2.0, 24, 5.0, 20.0, 10.0)

            def test_feature_names_reject_duplicates(self):
                with self.assertRaises(ValueError):
                    server._ensure_feature_names(["Boss-Extrude1", "Boss-Extrude1"])

            def test_pattern_count_rejects_one(self):
                with self.assertRaises(ValueError):
                    server._ensure_pattern_count(1)

            def test_circular_pattern_requires_single_axis(self):
                with self.assertRaises(ValueError):
                    server.circular_pattern(["Cut-Extrude1"], 4, 90.0)

                with self.assertRaises(ValueError):
                    server.circular_pattern(
                        ["Cut-Extrude1"],
                        4,
                        90.0,
                        axis_edge_id=3,
                        axis_face_id=9,
                    )

            def test_standard_holes_reject_unknown_hole_type(self):
                with self.assertRaises(ValueError):
                    server.create_standard_holes_on_face(
                        5,
                        [{"x_mm": 0, "y_mm": 10, "z_mm": 0}],
                        "M6",
                        hole_type="spotface",
                    )

            def test_standard_holes_require_depth_for_blind(self):
                with self.assertRaises(ValueError):
                    server.create_standard_holes_on_face(
                        5,
                        [{"x_mm": 0, "y_mm": 10, "z_mm": 0}],
                        "M6",
                        through_all=False,
                        depth_mm=0.0,
                    )

            def test_standard_holes_reject_small_counterbore(self):
                with self.assertRaises(ValueError):
                    server.create_standard_holes_on_face(
                        5,
                        [{"x_mm": 0, "y_mm": 10, "z_mm": 0}],
                        "M6",
                        hole_diameter_mm=6.6,
                        counterbore_diameter_mm=6.0,
                    )

            def test_assembly_mate_rejects_same_face(self):
                with self.assertRaises(ValueError):
                    server.add_assembly_mate(3, 3)

            def test_assembly_mate_requires_positive_distance(self):
                with self.assertRaises(ValueError):
                    server.add_assembly_mate(3, 4, mate_type="distance", distance_mm=0.0)

            def test_insert_component_requires_path(self):
                with self.assertRaises(ValueError):
                    server.insert_component("")

            def test_plane_index_rejects_out_of_range(self):
                with self.assertRaises(ValueError):
                    server._ensure_plane_index(3)

            def test_extrude_requires_depth_when_blind(self):
                with self.assertRaises(ValueError):
                    server.extrude_sketch("Sketch1", 0.0, through_all=False)

            def test_revolve_rejects_angle_over_360(self):
                with self.assertRaises(ValueError):
                    server.revolve_sketch("Sketch1", 1, angle_deg=361.0)

            def test_shell_requires_positive_thickness(self):
                with self.assertRaises(ValueError):
                    server.shell_faces([5], 0.0)

            def test_mirror_rejects_duplicate_features(self):
                with self.assertRaises(ValueError):
                    server.mirror_features(["Cut-Extrude1", "Cut-Extrude1"], 2)

            def test_explode_step_requires_components(self):
                with self.assertRaises(ValueError):
                    server.explode_assembly(mode="step")
