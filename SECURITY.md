# Security policy

## Supported code

Security fixes are accepted for the latest version on the default branch. Older deployments may require an upgrade before a fix can be applied.

## Reporting a vulnerability

Use GitHub's private vulnerability reporting feature from the repository **Security** tab. Include the affected component, impact, and a minimal reproduction. Do not create a public issue or include credentials, customer data, or a working exploit against a live deployment.

If private reporting is unavailable, contact the repository maintainers through a private channel listed in the repository profile. Do not send sensitive details in public discussions.

## Credentials and deployment

Never commit secrets or production configuration. If a credential is exposed, revoke or rotate it and review the logs of the system that credential could access. Removing the value from the latest commit does not remove it from Git history or existing clones.
