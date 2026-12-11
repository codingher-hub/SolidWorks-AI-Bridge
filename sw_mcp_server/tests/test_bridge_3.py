import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class BridgeTestsPart3(unittest.TestCase):
        @patch("bridge.call_sw")
        def test_standard_holes_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "hole_wizard"}

            result = server.create_standard_holes_on_face(
                5,
                [
                    {"x_mm": -40.0, "y_mm": 10.0, "z_mm": -30.0},
                    {"x_mm": 40.0, "y_mm": 10.0, "z_mm": -30.0},
                ],
                "M6",
            )

            self.assertEqual(result["type"], "hole_wizard")
            call_sw.assert_called_once_with(
                "/create_standard_holes_on_face",
                {
                    "face_id": 5,
                    "holes": [
                        {"x_mm": -40.0, "y_mm": 10.0, "z_mm": -30.0},
                        {"x_mm": 40.0, "y_mm": 10.0, "z_mm": -30.0},
                    ],
                    "standard": "iso",
                    "fastener": "socket_head_cap_screw",
                    "size": "M6",
                    "hole_type": "counterbore",
                    "through_all": True,
                    "depth_mm": 0.0,
                    "hole_diameter_mm": 0.0,
                    "counterbore_diameter_mm": 0.0,
                    "counterbore_depth_mm": 0.0,
                    "head_clearance_mm": 0.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_save_document_forwards_path(self, call_sw):
            call_sw.return_value = {"path": "C:\\tmp\\part.sldprt"}

            result = server.save_document("C:\\tmp\\part.sldprt")

            self.assertEqual(result["path"], "C:\\tmp\\part.sldprt")
            call_sw.assert_called_once_with(
                "/save_document",
                {"path": "C:\\tmp\\part.sldprt"},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_add_assembly_mate_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"mate_name": "Coincident1"}

            result = server.add_assembly_mate(3, 4, mate_type="distance", distance_mm=5.0)

            self.assertEqual(result["mate_name"], "Coincident1")
            call_sw.assert_called_once_with(
                "/add_assembly_mate",
                {
                    "face_id1": 3,
                    "face_id2": 4,
                    "mate_type": "distance",
                    "align": "closest",
                    "flip": False,
                    "distance_mm": 5.0,
                    "angle_deg": 0.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_sketch_line_forwards_points(self, call_sw):
            call_sw.return_value = {"entity_type": "line"}

            result = server.sketch_line(0.0, 0.0, 10.0, 20.0, 0.0, 10.0)

            self.assertEqual(result["entity_type"], "line")
            call_sw.assert_called_once_with(
                "/sketch_line",
                {
                    "start_x_mm": 0.0,
                    "start_y_mm": 0.0,
                    "start_z_mm": 10.0,
                    "end_x_mm": 20.0,
                    "end_y_mm": 0.0,
                    "end_z_mm": 10.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_extrude_sketch_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "boss"}

            result = server.extrude_sketch("Sketch1", 20.0, is_cut=False)

            self.assertEqual(result["type"], "boss")
            call_sw.assert_called_once_with(
                "/extrude_sketch",
                {
                    "sketch_name": "Sketch1",
                    "depth_mm": 20.0,
                    "is_cut": False,
                    "through_all": False,
                    "reverse": False,
                    "draft_angle_deg": 0.0,
                    "merge": True,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_shell_faces_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"feature_name": "Shell1"}

            result = server.shell_faces([5], 2.0)

            self.assertEqual(result["feature_name"], "Shell1")
            call_sw.assert_called_once_with(
                "/shell_faces",
                {
                    "face_ids": [5],
                    "thickness_mm": 2.0,
                    "outward": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_explode_assembly_forwards_auto_payload(self, call_sw):
            call_sw.return_value = {"mode": "auto"}

            result = server.explode_assembly()

            self.assertEqual(result["mode"], "auto")
            call_sw.assert_called_once_with(
                "/explode_assembly",
                {
                    "mode": "auto",
                    "component_names": [],
                    "distance_mm": 20.0,
                    "direction": "z",
                    "reverse": False,
                    "rotation_deg": 0.0,
                    "rotate_about_origin": False,
                    "auto_space": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_explode_assembly_forwards_step_payload(self, call_sw):
            call_sw.return_value = {"mode": "step"}

            result = server.explode_assembly(
                mode="step",
                component_names=["part-1"],
                distance_mm=30.0,
                direction="x",
            )

            self.assertEqual(result["mode"], "step")
            call_sw.assert_called_once_with(
                "/explode_assembly",
                {
                    "mode": "step",
                    "component_names": ["part-1"],
                    "distance_mm": 30.0,
                    "direction": "x",
                    "reverse": False,
                    "rotation_deg": 0.0,
                    "rotate_about_origin": False,
                    "auto_space": False,
                },
                180.0,
            )
