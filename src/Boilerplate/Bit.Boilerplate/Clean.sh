#!/bin/bash
# Deletes the build outputs git ignores in this project, with bit CLI. "bit clean --help" says what it deletes.
exec bit clean "$(dirname "$0")"
