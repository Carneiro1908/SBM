"""Start Vertex AI supervised fine-tuning from labeled JSONL in Cloud Storage."""

import os
import sys

from google import genai
from google.genai import types
from google.genai.types import HttpOptions

project = os.environ.get("GOOGLE_CLOUD_PROJECT")
location = os.getenv("GOOGLE_CLOUD_LOCATION", "europe-west1")
training_uri = os.environ.get("CASH_CLOSE_TRAINING_URI")
validation_uri = os.environ.get("CASH_CLOSE_VALIDATION_URI")

if not all((project, training_uri, validation_uri)):
    sys.exit("Defina GOOGLE_CLOUD_PROJECT, CASH_CLOSE_TRAINING_URI e CASH_CLOSE_VALIDATION_URI.")

os.environ["GOOGLE_CLOUD_PROJECT"] = project
os.environ["GOOGLE_CLOUD_LOCATION"] = location
os.environ["GOOGLE_GENAI_USE_ENTERPRISE"] = "True"
client = genai.Client(http_options=HttpOptions(api_version="v1beta1"))
job = client.tunings.tune(
    base_model="publishers/google/models/gemini-2.5-flash",
    training_dataset=types.TuningDataset(gcs_uri=training_uri),
    config=types.CreateTuningJobConfig(
        tuned_model_display_name="sbm-cash-close-reader",
        epoch_count=2,
        learning_rate_multiplier=1.0,
        validation_dataset=types.TuningDataset(gcs_uri=validation_uri),
    ),
)

print(f"Tuning job: {job.name}")
print(f"State: {job.state}")
print("Set VERTEX_MODEL_ID to the returned tuned_model.endpoint after the job succeeds.")
