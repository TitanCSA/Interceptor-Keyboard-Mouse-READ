# Security model

The READ installer registers a keyboard and mouse class filter and a control endpoint. The installer and examples require administrator rights. Without a capture owner, physical input follows the normal Windows path. Closing the SDK connection, or terminating its process, releases capture.

Device IDs refer to currently observed class-read endpoints. Use them with the same driver session and refresh after reconnecting a device. Software can modify input while it owns capture, so release the connection when processing stops.

The demo allowance and commercial authorization are enforced by the driver. The commercial verifier sends the supplied key and a driver challenge over HTTPS. The examples keep the key out of diagnostic output.
