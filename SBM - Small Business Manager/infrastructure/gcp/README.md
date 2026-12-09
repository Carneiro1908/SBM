# Google Cloud deployment example

This directory contains Terraform and Docker Compose examples for running SBM on Google Cloud. They are templates, not a ready-to-run configuration for a particular project.

## Before deployment

1. Create a dedicated Google Cloud project and enable only the required APIs.
2. Configure Workload Identity Federation for the repository and restrict its attribute condition to the intended owner, repository, branch, and workflow.
3. Use a dedicated service account with least-privilege roles. Do not grant project-wide Editor access.
4. Create a private Artifact Registry repository and a remote Terraform state bucket with uniform access and versioning.
5. Configure application, database, and signing secrets in the runtime secret manager and GitHub Actions settings.
6. Replace every placeholder in the Terraform variables, workflow variables, and deployment environment file.
7. Review the Terraform plan and workflow permissions before applying or deploying.

## Terraform

Initialize with a state bucket owned by the operator:

```bash
terraform -chdir=terraform init -backend-config="bucket=YOUR_STATE_BUCKET"
terraform -chdir=terraform plan -var="project_id=YOUR_PROJECT_ID"
```

Apply only after reviewing the plan and confirming the target project. The configuration may create billable resources and should be tested in a separate project first.

## Application deployment

GitHub Actions workflows use repository variables for non-secret project and region settings, and GitHub secrets or workload identity for credentials. External pull requests must not receive deployment credentials. Keep deploy jobs restricted to trusted branches and review changes before merging.

## Teardown

Review Terraform state and resource ownership before destroying infrastructure. Back up required data first. Terraform may not manage resources created outside its state.
