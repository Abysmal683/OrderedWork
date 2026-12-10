---
title: develop
owner: TBD
sources:
  - docs/how-to/develop.md
verified: 7d9fad6
status: stale
---

# How to build and test

Last reviewed: **2026-11-24**.


## Build and test
```
dotnet build Source/OrderedWork.Core/OrderedWork.Core.csproj -c Release
dotnet build Source/OrderedWork.csproj -c Release
dotnet run --project Tests/OrderedWork.Tests/OrderedWork.Tests.csproj -c Release
```
