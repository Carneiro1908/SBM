# Marketing site

This directory contains a static site for describing an SBM deployment. It is independent of the application APIs.

## Configuration

Copy `config.js.template` to the runtime configuration file used by the deployment and set `programUrl` to the login page for that deployment. Configure the site domain and program URL through the deployment environment. Use a domain you control; the committed example uses `example.org` placeholders.

Do not add personal contact details, real domains, customer screenshots, or credentials to the shared source. Each operator can provide their own support channel at deployment time.

## Local preview

Serve this directory with any static file server. For example:

```bash
python -m http.server 8080
```

Open <http://localhost:8080>. The login button remains hidden until a program URL is configured.
