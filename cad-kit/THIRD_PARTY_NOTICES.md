# Third-party notices

Esti CAD Kit is released under the MIT License ([LICENSE](LICENSE)). It includes the following third-party material. The licence of each applies to that material only.

## IBM Carbon Design System icons

* **What:** the ribbon button icons (PNG files embedded in `Esti-CAD-Kit.dll`, tinted at run time for the current ribbon theme).
* **Source:** IBM Carbon Design System, <https://github.com/carbon-design-system/carbon>.
* **Licence:** Apache License, Version 2.0. The full text is in [licenses/Apache-2.0.txt](licenses/Apache-2.0.txt) and is also installed with the plugin.
* **Copyright:** IBM Corp. and the Carbon Design System contributors.
* **Changes:** the plugin tints the icons at run time to match the ribbon theme. The icon files themselves are as published by Carbon.

## Autodesk, Bricsys and ZWSOFT programming interfaces

The plugin is built against the programming interface libraries of AutoCAD, BricsCAD and ZWCAD (for example `AcMgd.dll`, `AcDbMgd.dll`). They are **not** part of this repository and are **not** included in the plugin or its installers. They belong to their owners and are used under the licence of the program they come with.

## What is not included

The unit tests use the open-source packages xUnit, Microsoft.NET.Test.Sdk and the AutoCAD.NET reference package for compile checks. They are restored when you build and are not shipped with the plugin.
