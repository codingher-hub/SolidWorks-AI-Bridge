import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class BridgeTestsPart4(unittest.TestCase):
        @patch("bridge.call_sw")
        def test_check_interference_forwards_options(self, call_sw):
            call_sw.return_value = {"interference_count": 1}

            result = server.check_interference(ignore_hidden_bodies=False)

            self.assertEqual(result["interference_count"], 1)
            call_sw.assert_called_once_with(
                "/check_interference",
                {
                    "treat_coincidence_as_interference": False,
                    "include_multibody": True,
                    "ignore_hidden_bodies": False,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_create_subassembly_forwards_payload(self, call_sw):
            call_sw.return_value = {"created": True}

            result = server.create_subassembly("C:\\tmp\\sub.sldasm", ["part-1"])

            self.assertTrue(result["created"])
            call_sw.assert_called_once_with(
                "/create_subassembly",
                {
                    "path": "C:\\tmp\\sub.sldasm",
                    "component_names": ["part-1"],
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_set_assembly_lightweight_forwards_payload(self, call_sw):
            call_sw.return_value = {"mode": "lightweight"}

            result = server.set_assembly_lightweight()

            self.assertEqual(result["mode"], "lightweight")
            call_sw.assert_called_once_with(
                "/set_assembly_lightweight",
                {"component_names": [], "mode": "lightweight"},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_new_document_forwards_payload(self, call_sw):
            call_sw.return_value = {"title": "零件1"}

            result = server.new_document(type="part")

            self.assertEqual(result["title"], "零件1")
            call_sw.assert_called_once_with(
                "/new_document",
                {"type": "part", "template_path": ""},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_open_document_forwards_payload(self, call_sw):
            call_sw.return_value = {"document": {"title": "part1.SLDPRT"}}

            result = server.open_document("C:\\tmp\\part1.SLDPRT", lightweight=True)

            self.assertEqual(result["document"]["title"], "part1.SLDPRT")
            call_sw.assert_called_once_with(
                "/open_document",
                {
                    "path": "C:\\tmp\\part1.SLDPRT",
                    "configuration": "",
                    "read_only": False,
                    "lightweight": True,
                    "activate": True,
                    "silent": True,
                },
                180.0,
            )

        @patch("bridge.call_sw")
        def test_activate_document_forwards_payload(self, call_sw):
            call_sw.return_value = {"document": {"active": True}}

            result = server.activate_document(name="part1.SLDPRT")

            self.assertTrue(result["document"]["active"])
            call_sw.assert_called_once_with(
                "/activate_document",
                {"name": "part1.SLDPRT", "path": ""},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_close_document_forwards_payload(self, call_sw):
            call_sw.return_value = {"closed": True}

            result = server.close_document(path="C:\\tmp\\part1.SLDPRT", save=True)

            self.assertTrue(result["closed"])
            call_sw.assert_called_once_with(
                "/close_document",
                {"name": "", "path": "C:\\tmp\\part1.SLDPRT", "save": True},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_save_active_document_forwards_request(self, call_sw):
            call_sw.return_value = {"title": "part1.SLDPRT"}

            result = server.save_active_document()

            self.assertEqual(result["title"], "part1.SLDPRT")
            call_sw.assert_called_once_with("/save_active_document", {}, 180.0)

        @patch("bridge.call_sw")
        def test_save_document_as_forwards_path(self, call_sw):
            call_sw.return_value = {"path": "C:\\tmp\\part2.SLDPRT"}

            result = server.save_document_as("C:\\tmp\\part2.SLDPRT")

            self.assertEqual(result["path"], "C:\\tmp\\part2.SLDPRT")
            call_sw.assert_called_once_with(
                "/save_document_as",
                {"path": "C:\\tmp\\part2.SLDPRT"},
                180.0,
            )

        @patch("bridge.call_sw")
        def test_list_documents_forwards_request(self, call_sw):
            call_sw.return_value = {"document_count": 2}

            result = server.list_documents()

            self.assertEqual(result["document_count"], 2)
            call_sw.assert_called_once_with("/list_documents", {}, 30.0)
