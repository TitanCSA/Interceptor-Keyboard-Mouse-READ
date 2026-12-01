# Compatibility

The READ edition targets Windows 10 and Windows 11 x64 keyboard and mouse stacks that expose class input through the read interface. A physical transport or vendor filter may affect whether Windows exposes a suitable READ endpoint. The SDK lists endpoints only after observing compatible input.

The signed demo was installed, loaded after restart and removed in Hyper-V guests running Windows 10 22H2 build 19045.3803 and Windows 11 26H2 build 26300.10075. See the [installation, SDK and removal results](https://titancsa.github.io/assets/interceptor-read-sdk-smoke-2026-12-01.json). Separate queue and input tests used virtual HID fixtures in Windows 10 and Windows 11 guests. See the [API guide](API.md) for the packet and device model.

The bundled examples target demo 1.0.11.26. The commercial company ZIP supplies the matching commercial SDK and activation support. Generic Interceptor editions and language wrappers target their own driver interfaces.
