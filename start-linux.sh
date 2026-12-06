#!/usr/bin/env bash
set -e
cd "$(dirname "$0")"
dotnet restore
dotnet run --urls http://localhost:5080
