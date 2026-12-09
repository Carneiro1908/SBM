# ntfy notifications

SBM can publish operational notifications through an ntfy server. The server URL and topic names are deployment configuration and must not contain credentials in source control.

Configure the platform notification settings in the administrative interface, then configure a separate topic for each business where tenant-specific messages are required. Do not reuse a private administrative topic for customer-facing notifications.

Use HTTPS and access controls on the ntfy server. Treat topic URLs as sensitive if they grant publish or subscribe access. Keep credentials in the deployment secret manager and avoid logging full notification payloads when they contain personal or financial data.
