import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class BridgeTestsPart1(unittest.TestCase):
        @patch("bridge.httpx.Client")
        def test_call_sw_returns_data(self, client_class):
            client = MagicMock()
            response = MagicMock()
            response.is_error = False
            response.json.return_value = {"ok": True, "data": {"value": 3}}
            client.post.return_value = response
            client_class.return_value.__enter__.return_value = client

            result = server._call_sw("/health")

            self.assertEqual(result, {"value": 3})
            client.post.assert_called_once_with(
                "http://127.0.0.1:5100/health",
                json={},
            )

        @patch("bridge.httpx.Client")
        def test_call_sw_raises_stable_error(self, client_class):
            client = MagicMock()
            response = MagicMock()
            response.is_error = True
            response.status_code = 400
            response.json.return_value = {
                "ok": False,
                "error": {
                    "code": "FACE_ID_EXPIRED",
                    "message": "面编号已经失效。",
                    "detail": "cache",
                },
            }
            client.post.return_value = response
            client_class.return_value.__enter__.return_value = client

            with self.assertRaises(server.SolidWorksError) as context:
                server._call_sw("/extrude_circle_on_face")

            self.assertEqual(context.exception.code, "FACE_ID_EXPIRED")

        @patch("bridge.call_sw")
        def test_create_rectangular_boss_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "boss"}

            result = server.create_rectangular_boss_on_face(
                5,
                0.0,
                10.0,
                0.0,
                40.0,
                30.0,
                8.0,
            )

            self.assertEqual(result["type"], "boss")
            call_sw.assert_called_once_with(
                "/extrude_rectangle_on_face",
                {
                    "face_id": 5,
                    "center_x_mm": 0.0,
                    "center_y_mm": 10.0,
                    "center_z_mm": 0.0,
                    "length_mm": 40.0,
                    "width_mm": 30.0,
                    "depth_mm": 8.0,
                    "is_cut": False,
                    "reverse": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_cut_rectangular_pocket_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "pocket"}

            result = server.cut_rectangular_pocket_on_face(
                5,
                0.0,
                10.0,
                0.0,
                40.0,
                30.0,
                5.0,
            )

            self.assertEqual(result["type"], "pocket")
            call_sw.assert_called_once_with(
                "/extrude_rectangle_on_face",
                {
                    "face_id": 5,
                    "center_x_mm": 0.0,
                    "center_y_mm": 10.0,
                    "center_z_mm": 0.0,
                    "length_mm": 40.0,
                    "width_mm": 30.0,
                    "depth_mm": 5.0,
                    "is_cut": True,
                    "reverse": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_cut_counterbore_holes_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"type": "counterbore"}

            result = server.cut_counterbore_holes_on_face(
                5,
                6.6,
                11.0,
                5.0,
                [
                    {"x_mm": -50.0, "y_mm": 10.0, "z_mm": 0.0},
                    {"x_mm": 50.0, "y_mm": 10.0, "z_mm": 0.0},
                ],
            )

            self.assertEqual(result["type"], "counterbore")
            call_sw.assert_called_once_with(
                "/cut_counterbore_holes_on_face",
                {
                    "face_id": 5,
                    "hole_diameter_mm": 6.6,
                    "counterbore_diameter_mm": 11.0,
                    "counterbore_depth_mm": 5.0,
                    "holes": [
                        {"x_mm": -50.0, "y_mm": 10.0, "z_mm": 0.0},
                        {"x_mm": 50.0, "y_mm": 10.0, "z_mm": 0.0},
                    ],
                    "through_all": True,
                    "hole_depth_mm": 0.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_inspect_edges_forwards_request(self, call_sw):
            call_sw.return_value = {"total_edges": 12}

            result = server.inspect_edges()

            self.assertEqual(result["total_edges"], 12)
            call_sw.assert_called_once_with("/inspect_edges", timeout=180.0)

        @patch("bridge.call_sw")
        def test_fillet_edges_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"edge_count": 4}

            result = server.fillet_edges([1, 2, 3, 4], 5.0)

            self.assertEqual(result["edge_count"], 4)
            call_sw.assert_called_once_with(
                "/fillet_edges",
                {
                    "edge_ids": [1, 2, 3, 4],
                    "radius_mm": 5.0,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_chamfer_edges_forwards_validated_payload(self, call_sw):
            call_sw.return_value = {"edge_count": 4}

            result = server.chamfer_edges([1, 2, 3, 4], 2.0, 45.0)

            self.assertEqual(result["edge_count"], 4)
            call_sw.assert_called_once_with(
                "/chamfer_edges",
                {
                    "edge_ids": [1, 2, 3, 4],
                    "distance_mm": 2.0,
                    "angle_deg": 45.0,
                },
                180.0,
            )
