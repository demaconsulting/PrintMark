# Security Policy

## Supported Versions

We release patches for security vulnerabilities in the following versions:

| Version | Supported |
| --- | --- |
| Latest | :white_check_mark: |
| < Latest | :x: |

## Reporting a Vulnerability

We take the security of PrintMark seriously. If you believe you have found a
security vulnerability, please report it to us as described below.

### How to Report

**Please do not report security vulnerabilities through public GitHub issues.**

Instead, please report them using one of the following methods:

- **Preferred**: [GitHub Security Advisories][security-advisories] - Use the private vulnerability reporting feature
- **Alternative**: Contact the project maintainers directly through GitHub

Please include the following information in your report:

- **Type of vulnerability** (e.g., SQL injection, cross-site scripting, etc.)
- **Full path** of source file(s) related to the vulnerability
- **Location** of the affected source code (tag/branch/commit or direct URL)
- **Step-by-step instructions** to reproduce the issue
- **Proof-of-concept or exploit code** (if possible)
- **Impact** of the issue, including how an attacker might exploit it

### What to Expect

After submitting a vulnerability report, you can expect:

1. **Acknowledgment**: We will acknowledge receipt of your vulnerability report promptly
2. **Investigation**: We will investigate the issue and determine its impact and severity
3. **Updates**: We will keep you informed of our progress as we work on a fix
4. **Resolution**: Once the vulnerability is fixed, we will:
   - Release a security patch
   - Publicly disclose the vulnerability (with credit to you, if desired)
   - Update this security policy as needed

### Response Timeline

- **Initial Response**: Promptly
- **Status Update**: Regular updates as investigation progresses
- **Fix Timeline**: Varies based on severity and complexity

### Security Update Policy

Security updates will be released as:

- **Critical vulnerabilities**: Patch release as soon as possible
- **High severity**: Patch release within 30 days
- **Medium/Low severity**: Included in the next regular release

## Security Best Practices

When using PrintMark, we recommend following these security best practices:

### Input Validation

- Be cautious when compiling Markdown from untrusted sources: very large or deeply nested documents use memory and time
  in proportion to their size, so limit the size of input that you accept
- Validate the paths that you pass to the library or to the tool, because the output file is created or replaced
- Use the latest version of PrintMark to benefit from security updates

### Dependencies

- Keep PrintMark and its dependencies up to date
- Review the release notes for security-related updates
- Use `dotnet list package --vulnerable` to check for vulnerable dependencies

### Usage Environment

- Use PrintMark with the minimum required permissions: it needs read access to the Markdown files and write access to
  the folder of the output file (and of the log and results files, when you use those options)
- Follow secure coding practices when integrating the library

## Known Security Considerations

### Data Handling

PrintMark compiles the Markdown that it is given into a PDF file. It does not use the network, run external programs,
or run the content of the Markdown: it does not fetch images, does not follow links, and does not interpret HTML, which
it reports and replaces by its text. Links to `http`, `https`, and `mailto` addresses are written to the PDF file as
links, and other link targets are written as plain text. Users should:

- Treat the PDF file like any other document that contains the text of its sources, including any sensitive text
- Be cautious when processing Markdown from untrusted sources

## Security Disclosure Policy

When we receive a security bug report, we will:

1. Confirm the problem and determine affected versions
2. Audit code to find similar problems
3. Prepare fixes for all supported versions
4. Release patches as soon as possible

We will credit security researchers who report vulnerabilities responsibly. If you would like to be credited:

- Provide your name or pseudonym
- Optionally provide a link to your website or GitHub profile
- Let us know if you prefer to remain anonymous

## Third-Party Dependencies

PrintMark relies on third-party packages. We:

- Regularly update dependencies to address known vulnerabilities
- Use Dependabot to monitor for security updates
- Review security advisories for all dependencies

To check for vulnerable dependencies yourself:

```bash
dotnet list package --vulnerable
```

## Contact

For security concerns, please use [GitHub Security Advisories][security-advisories] or contact the project
maintainers directly through GitHub.

For general bugs and feature requests, please use [GitHub Issues][issues].

## Additional Resources

- [OWASP Secure Coding Practices][owasp-practices]
- [.NET Security Best Practices][dotnet-security]
- [GitHub Security Advisories][security-advisories]

Thank you for helping keep PrintMark and its users safe!

[security-advisories]: https://github.com/demaconsulting/PrintMark/security/advisories
[issues]: https://github.com/demaconsulting/PrintMark/issues
[owasp-practices]: https://owasp.org/www-project-secure-coding-practices-quick-reference-guide/
[dotnet-security]: https://learn.microsoft.com/en-us/dotnet/standard/security/
