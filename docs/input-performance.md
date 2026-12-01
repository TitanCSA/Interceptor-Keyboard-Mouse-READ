# Input processing and measurements

The driver owns the queue. `Receive` drains a batch, and `Send` queues one output packet. Delivery timing depends on the Windows read path, the application and the device. A successful send measures queue acceptance.

The queue and input tests used virtual HID fixtures in Hyper-V on Windows 10 and Windows 11. The tests covered concurrent input, cross-device routing, disconnect and reconnect, and capture release. These VM tests describe the tested setup.
