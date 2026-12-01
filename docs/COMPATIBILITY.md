# Compatibility

The READ edition targets Windows 10 and Windows 11 x64 keyboard and mouse stacks that expose class input through the read interface. A physical transport or vendor filter may affect whether Windows exposes a suitable READ endpoint. The SDK lists endpoints only after observing compatible input.

The signed packages were installed, loaded after reboot and removed in Windows 11 26H2 build 26300.10075. Kernel queue and input tests also ran in Windows 10 and Windows 11 Hyper-V guests with virtual HID fixtures. See the [API guide](API.md) for the packet and device model.

The bundled examples target demo 1.0.11.26. The commercial company ZIP supplies the matching commercial SDK and activation support. Generic Interceptor editions and language wrappers target their own driver interfaces.
