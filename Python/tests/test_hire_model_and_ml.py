import os
import sys
import tempfile
import unittest

PYTHON_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if PYTHON_ROOT not in sys.path:
    sys.path.insert(0, PYTHON_ROOT)

from services.scoring import hire_model_service, ml_service


class TestHireModelAndMlService(unittest.TestCase):
    def setUp(self):
        self._tmpdir = tempfile.TemporaryDirectory()
        self._orig_dir = hire_model_service.MODEL_DIR
        self._orig_model = hire_model_service.MODEL_PATH
        self._orig_meta = hire_model_service.META_PATH
        hire_model_service.MODEL_DIR = self._tmpdir.name
        hire_model_service.MODEL_PATH = os.path.join(self._tmpdir.name, "hire.joblib")
        hire_model_service.META_PATH = os.path.join(self._tmpdir.name, "hire.json")
        hire_model_service._cached_model = None
        hire_model_service._cached_meta = None

    def tearDown(self):
        hire_model_service.MODEL_DIR = self._orig_dir
        hire_model_service.MODEL_PATH = self._orig_model
        hire_model_service.META_PATH = self._orig_meta
        hire_model_service._cached_model = None
        hire_model_service._cached_meta = None
        self._tmpdir.cleanup()

    def test_insufficient_data_returns_honest_guard(self):
        res = hire_model_service.train_hire_model([
            {"fit_score": 85, "matched_skills_count": 5, "missing_skills_count": 1, "years_of_experience": 3, "has_degree": True, "label": 1},
            {"fit_score": 30, "matched_skills_count": 1, "missing_skills_count": 5, "years_of_experience": 0, "has_degree": False, "label": 0},
        ])
        self.assertFalse(res["is_success"])
        self.assertEqual(res["model_status"], "insufficient_data")

    def test_train_and_predict_hire_probability(self):
        samples = []
        for i in range(15):
            samples.append({
                "fit_score": 78 + (i % 15),
                "matched_skills_count": 5 + (i % 3),
                "missing_skills_count": i % 2,
                "years_of_experience": 2.5 + (i % 4),
                "semantic_similarity": 75 + (i % 15),
                "has_degree": True,
                "label": 1,
            })
        for i in range(15):
            samples.append({
                "fit_score": 20 + (i % 25),
                "matched_skills_count": i % 2,
                "missing_skills_count": 4 + (i % 3),
                "years_of_experience": 0.5 * (i % 2),
                "semantic_similarity": 25 + (i % 20),
                "has_degree": False,
                "label": 0,
            })

        train_res = hire_model_service.train_hire_model(samples)
        self.assertTrue(train_res["is_success"])
        self.assertEqual(train_res["model_status"], "trained")
        self.assertGreaterEqual(train_res["metrics"]["accuracy"], 0.8)
        self.assertEqual(len(train_res["feature_importances"]), 6)

        high_pred = hire_model_service.predict_hire_probability({
            "fit_score": 90,
            "matched_skills_count": 7,
            "missing_skills_count": 0,
            "years_of_experience": 4,
            "semantic_similarity": 88,
            "has_degree": True,
        })
        low_pred = hire_model_service.predict_hire_probability({
            "fit_score": 22,
            "matched_skills_count": 0,
            "missing_skills_count": 6,
            "years_of_experience": 0,
            "semantic_similarity": 20,
            "has_degree": False,
        })
        self.assertEqual(high_pred["model_status"], "trained")
        self.assertGreater(high_pred["hire_probability"], low_pred["hire_probability"])

    def test_semantic_similarity_returns_valid_score_and_method(self):
        res = ml_service.calculate_semantic_similarity(
            "Backend Developer C# ASP.NET Core SQL Server Docker",
            "Tuyển lập trình viên Backend .NET C# ASP.NET Core SQL Server",
        )
        self.assertGreater(res["score"], 0.0)
        self.assertIn(res["method"], ("sentence_transformer", "tfidf_fallback"))


if __name__ == "__main__":
    unittest.main()
