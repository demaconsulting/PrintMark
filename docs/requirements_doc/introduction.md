# Introduction

This document contains the requirements for the PrintMark project.

## Purpose

PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#, without Pandoc, a headless browser,
or WeasyPrint. It ships as the `DemaConsulting.PrintMark` .NET library and the `printmark` command-line tool. This
document states what the library and the tool shall do, so that users can judge whether they fit a documentation
workflow, and so that every requirement can be traced to the design, the code, and the tests that prove it.

## Scope

This requirements document covers:

- The library: compiling Markdown into a PDF file, the supported Markdown, page layout, tagged structure, embedded
  fonts, metadata, reproducible output, and diagnostics
- The tool: compiling files from the command line, options, built-in help, self-validation, logging, and exit codes
- The runtime OTS items and the Shared Package that the library and the tool rely on
- Multi-platform and multi-runtime support
- Quality and OTS tool requirements for documentation generation and CI/CD integration

## Audience

This document is intended for:

- Software developers working on PrintMark
- Quality assurance teams validating requirements
- Project stakeholders reviewing project scope
- Users understanding the capabilities of the library and the tool
