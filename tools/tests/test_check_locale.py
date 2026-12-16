import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

root = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("check_locale", root / "tools" / "check_locale.py")
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

class LocaleCheck(unittest.TestCase):
    def test_partial_and_placeholders(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "de.json"
            path.write_text(json.dumps({"common.carCount": {"one": "Auto", "other": "{count} Autos"}}), encoding="utf-8")
            errors, warnings = module.check(path, {"common.carCount": {"one": "{count} car", "other": "{count} cars"}, "another": "A"})
            self.assertFalse(errors)
            self.assertTrue(any("placeholders" in w for w in warnings))
            self.assertTrue(any("missing" in w for w in warnings))
    def test_bad_values_and_duplicate_keys(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "de.json"
            path.write_text('{"a": 1}', encoding="utf-8")
            self.assertTrue(module.check(path, {"a": "A"})[0])
            path.write_text('{"a": "x", "a": "y"}', encoding="utf-8")
            with self.assertRaises(ValueError): module.read_json(path)

if __name__ == "__main__": unittest.main()
