# Reading to display

Program.cs owns the WinForms window and tray. A 500 ms timer skips overlapping ticks. Setup pauses new ticks. Each sample updates the preview before any USB write. Opening and writing use worker tasks. Startup and sign-in are opt-in. A shared mutex prevents two desktop versions running in one session.

Feeds.cs samples local sources, caches web readings and discards results from previous configuration generations. Requests have a six-second timeout, a 1 MiB response limit and no automatic redirects. Auto prefers game, simulator, active print, music, then GPU or download. Heat and volume can override output.

Hardware.cs talks to HID 1B80:B538 with 65-byte input and output reports. Core.Frame prepends a zero report ID to the WebHID payload. Bytes 5–8 and 10–13 mirror the three digits and decimal flag. Byte 17 is the low byte of the preceding sum. The initialization command differs from zero. Replies must retain the header and selected CPU/GPU mode. A failure releases the connection. Do not broaden USB matching without device evidence.

FpsRows.cs filters timing rows by PID, selects the busiest swap chain over 1.8 seconds and computes 1000 divided by mean frame time in milliseconds. This estimate can differ from the game's counter. The optional helper is checked on launch and shutdown.

## Verification

The regression digest uses the original 0.4 WebHID packet function. Hash the 64-byte initialization payload, then for each i from 0 through 999 append a three-digit integer and the zero-padded one-decimal representation of i / 10, each encoded as a full packet. The Windows report ID is excluded.

For a device check record Windows build, panel mode, expected and observed digits with 0, 42.0, 99.9 and 999, disconnect/reconnect and return to ZEUS CAST. Omit serials and account details.
