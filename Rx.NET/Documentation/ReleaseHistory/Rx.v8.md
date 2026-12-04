# Rx Release History v8.0

## 8.0.0

Supported on .NET 10.0, and .NET 11.0.

New features:

* Substantially reduce NativeAOT binary size in code using `FromEvent`. (Thanks to [Sergio Pedri](https://github.com/Sergio0694)'s  [PR 2386](https://github.com/dotnet/reactive/pull/2386))

### Breaking changes

* Dropped support for out-of-support target frameworks (.NET 8.0, .NET 9.0)
