# LibreWPF for desktop execution on macOS

Desktop uses `LibreWPF.Sdk/0.1.0-preview.69` so the WPF client can run on macOS as well as Windows.
The owner chose this pinned preview SDK to retain WPF and MVVM while extending execution beyond the Windows-only Microsoft WPF runtime.
This refines the [WPF client decision](0001-wpf-client-and-microservice-backend.md); the initial scope remains an entry point and empty window.

The [published SDK documentation](https://www.nuget.org/packages/LibreWPF.Sdk/) describes portable execution with the WPF project shape.
Building and opening the empty window on macOS and Windows remain implementation acceptance checks, not verified results of this decision.
