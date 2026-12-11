import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class BridgeTestsPart2(unittest.TestCase):
        @patch("bridge.call_sw")
        def test_create_plate_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"feature_name": "Plate"}

            result = server.create_plate(200.0, 120.0, 10.0, 10.0)

            self.assertEqual(result["feature_name"], "Plate")
            call_sw.assert_called_once_with(
                "/create_plate",
                {
                    "length_mm": 200.0,
                    "width_mm": 120.0,
                    "thickness_mm": 10.0,
                    "corner_radius_mm": 10.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_create_mounting_plate_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"hole_count": 4}

            result = server.create_mounting_plate(
                200.0,
                120.0,
                10.0,
                10.0,
                6.6,
                15.0,
            )

            self.assertEqual(result["hole_count"], 4)
            call_sw.assert_called_once_with(
                "/create_mounting_plate",
                {
                    "length_mm": 200.0,
                    "width_mm": 120.0,
                    "thickness_mm": 10.0,
                    "corner_radius_mm": 10.0,
                    "hole_diameter_mm": 6.6,
                    "hole_inset_mm": 15.0,
                    "through_all": True,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_cut_circles_on_face_forwards_holes(self, call_sw):
            call_sw.return_value = {"hole_count": 2}

            result = server.cut_circles_on_face(
                9,
                8.0,
                [
                    {"x_mm": 0.0, "y_mm": 10.0, "z_mm": 0.0},
                    {"x_mm": 50.0, "y_mm": 10.0, "z_mm": 0.0},
                ],
            )

            self.assertEqual(result["hole_count"], 2)
            call_sw.assert_called_once_with(
                "/cut_circles_on_face",
                {
                    "face_id": 9,
                    "diameter_mm": 8.0,
                    "holes": [
                        {"x_mm": 0.0, "y_mm": 10.0, "z_mm": 0.0},
                        {"x_mm": 50.0, "y_mm": 10.0, "z_mm": 0.0},
                    ],
                    "through_all": True,
                    "depth_mm": 0.0,
                    "reverse": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_inspect_model_forwards_density(self, call_sw):
            call_sw.return_value = {"mass_kg": 1.867}

            result = server.inspect_model(2700.0)

            self.assertEqual(result["mass_kg"], 1.867)
            call_sw.assert_called_once_with(
                "/inspect_model",
                {"density_kg_m3": 2700.0},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_create_spur_gear_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"feature_name": "SpurGear_m2_z24"}

            result = server.create_spur_gear(2.0, 24, 20.0, 20.0, 10.0)

            self.assertEqual(result["feature_name"], "SpurGear_m2_z24")
            call_sw.assert_called_once_with(
                "/create_spur_gear",
                {
                    "module_mm": 2.0,
                    "teeth": 24,
                    "pressure_angle_deg": 20.0,
                    "face_width_mm": 20.0,
                    "bore_diameter_mm": 10.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_linear_pattern_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "linear_pattern"}

            result = server.linear_pattern(
                ["Cut-Extrude1"],
                3,
                3,
                30.0,
            )

            self.assertEqual(result["type"], "linear_pattern")
            call_sw.assert_called_once_with(
                "/linear_pattern",
                {
                    "feature_names": ["Cut-Extrude1"],
                    "direction_edge_id": 3,
                    "count": 3,
                    "spacing_mm": 30.0,
                    "direction_edge2_id": 0,
                    "count2": 1,
                    "spacing2_mm": 0.0,
                    "reverse1": False,
                    "reverse2": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_circular_pattern_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "circular_pattern"}

            result = server.circular_pattern(
                ["Cut-Extrude1"],
                4,
                90.0,
                axis_face_id=9,
            )

            self.assertEqual(result["type"], "circular_pattern")
            call_sw.assert_called_once_with(
                "/circular_pattern",
                {
                    "feature_names": ["Cut-Extrude1"],
                    "axis_edge_id": 0,
                    "axis_face_id": 9,
                    "count": 4,
                    "spacing_deg": 90.0,
                    "reverse": False,
                    "equal_spacing": True,
                },
                180.0,
            )
