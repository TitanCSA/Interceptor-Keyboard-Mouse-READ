# Selected keyboard

The driver captures eligible keyboard and mouse packets for the active READ owner. To apply a remapping to one keyboard, compare its `DeviceID` with the selected ID before changing the packet. Forward the other inputs unchanged.

Use `ListDevices()` to list observed endpoints. Move or press a key on a newly connected device if it has yet to appear. IDs are runtime endpoints and can change after reconnecting.
