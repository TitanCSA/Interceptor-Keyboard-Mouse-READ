# Signed READ driver

The public release ships the Windows x64 demo driver as Microsoft-signed binaries. The [installer payload](../Installer/UI/Package/Payload) contains the READ class filter, demo clock, INF, catalog and control installer files. The [build guide](../docs/BUILD.md) shows how to rebuild the user-mode tools around that payload.

Run `.\driver\Build.ps1` to verify and export the public signed payload. The script packages the supplied kernel binaries.
