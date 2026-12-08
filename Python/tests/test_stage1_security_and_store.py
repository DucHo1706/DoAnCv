import json
import tempfile
import threading
import unittest
from pathlib import Path
from unittest.mock import patch

from services.mining import mining_model_store
from services.mining import apriori_service
from controllers import analysis_controller


class TestStage1SecurityAndStore(unittest.TestCase):
    def test_extract_cv_controller_imports_nlp_processor(self):
        self.assertTrue(
            hasattr(analysis_controller, "nlp_processor"),
            "analysis_controller must import nlp_processor for POST /extract-cv",
        )
        self.assertTrue(callable(analysis_controller.nlp_processor.extract_information))

    def test_mining_model_store_concurrent_saves_preserve_all_domains(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            result_path = str(Path(tmpdir) / "rules.json")
            metadata_path = str(Path(tmpdir) / "rules_meta.json")
            errors: list[Exception] = []

            def worker(idx: int):
                try:
                    mining_model_store.save_domain_model(
                        result_path=result_path,
                        metadata_path=metadata_path,
                        domain=f"Domain {idx}",
                        result_key="rules",
                        results=[{"antecedent": [f"Skill{idx}"], "consequent": ["Git"], "confidence": 0.9}],
                        metadata={"status": "success", "domain": f"Domain {idx}", "dataset_id": f"ds-{idx}"},
                        reset_models=False,
                    )
                except Exception as exc:
                    errors.append(exc)

            threads = [threading.Thread(target=worker, args=(i,)) for i in range(8)]
            for t in threads:
                t.start()
            for t in threads:
                t.join()

            self.assertEqual(errors, [])
            models = mining_model_store.load_models(result_path, metadata_path, "rules")
            self.assertEqual(len(models), 8)
            meta = json.loads(Path(metadata_path).read_text(encoding="utf-8"))
            self.assertEqual(meta.get("version"), 2)
            self.assertEqual(len(meta.get("models", {})), 8)

    def test_apriori_skip_does_not_clobber_v2_metadata(self):
        with tempfile.TemporaryDirectory() as tmpdir:
            rules_path = str(Path(tmpdir) / "rules.json")
            meta_path = str(Path(tmpdir) / "rules_meta.json")
            mining_model_store.save_domain_model(
                result_path=rules_path,
                metadata_path=meta_path,
                domain="IT",
                result_key="rules",
                results=[{"antecedent": ["Python"], "consequent": ["SQL"], "confidence": 0.8}],
                metadata={"status": "success", "domain": "IT"},
            )
            with patch.object(apriori_service, "RULES_FILE", rules_path), patch.object(
                apriori_service, "RULES_METADATA_FILE", meta_path
            ):
                rules, meta = apriori_service.train_and_save_rules_with_metadata(
                    transactions_list=[],
                    domain=None,
                    taxonomy_skills=None,
                )
            self.assertEqual(rules, [])
            self.assertEqual(meta.get("status"), "skipped")
            stored_meta = json.loads(Path(meta_path).read_text(encoding="utf-8"))
            self.assertEqual(stored_meta.get("version"), 2)
            self.assertIn("it", stored_meta.get("models", {}))


if __name__ == "__main__":
    unittest.main()
