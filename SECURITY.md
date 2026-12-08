# Security policy

## Supported versions

Only the latest release receives security fixes. Please update the server and the extension
before reporting an issue.

## Reporting a vulnerability

Please **do not open a public issue** for security problems.

Report them privately through GitHub instead: open the
[Security tab](https://github.com/antonio-cervo/ACBookSync/security) of this repository and click
**Report a vulnerability**. Include the affected component (server, extension or desktop
client), the version, and the steps to reproduce the problem.

You should get a first reply within a week. Once a fix is released, the advisory is published
with credit to the reporter, unless you prefer to stay anonymous.

## Deployment recommendations

- Do not expose the server directly to the internet over plain HTTP. Use an HTTPS reverse proxy
  or a VPN.
- Use a long, random admin token, and keep it only on the machine you administer from.
- Give each browser its own device token, and revoke the token of a device you no longer use.
- Back up the `data/` folder: it holds the SQLite database with all your bookmarks.
