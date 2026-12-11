import sys
import unittest
from pathlib import Path
from unittest.mock import MagicMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import bridge
import server


class ValidationTestsPart2(unittest.TestCase):
            def test_explode_rejects_unknown_direction(self):
                with self.assertRaises(ValueError):
                    server.explode_assembly(
                        mode="step",
                        component_names=["part-1"],
                        direction="diagonal",
                    )

            def test_explode_rejects_rotation_over_360(self):
                with self.assertRaises(ValueError):
                    server.explode_assembly(
                        mode="step",
                        component_names=["part-1"],
                        rotation_deg=361.0,
                    )

            def test_create_subassembly_requires_sldasm(self):
                with self.assertRaises(ValueError):
                    server.create_subassembly("C:\\tmp\\sub.sldprt", ["part-1"])

            def test_create_subassembly_requires_components(self):
                with self.assertRaises(ValueError):
                    server.create_subassembly("C:\\tmp\\sub.sldasm", [])

            def test_component_names_reject_duplicates(self):
                with self.assertRaises(ValueError):
                    server._ensure_component_names(["part-1", "part-1"])

            def test_component_names_reject_empty_value(self):
                with self.assertRaises(ValueError):
                    server._ensure_component_names([""])

            def test_lightweight_rejects_unknown_mode(self):
                with self.assertRaises(ValueError):
                    server.set_assembly_lightweight(mode="half")

            def test_new_document_rejects_unknown_type(self):
                with self.assertRaises(ValueError):
                    server.new_document(type="sheet")

            def test_open_document_requires_path(self):
                with self.assertRaises(ValueError):
                    server.open_document("")

            def test_activate_document_requires_identifier(self):
                with self.assertRaises(ValueError):
                    server.activate_document()

            def test_close_document_requires_identifier(self):
                with self.assertRaises(ValueError):
                    server.close_document()

            def test_save_document_as_requires_path(self):
                with self.assertRaises(ValueError):
                    server.save_document_as("")
