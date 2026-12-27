## Simple Drawing Stabilizer
This is a simple stabilizer for drawing using vector math and a velocity-adaptive low pass filter to reduce any jitter

I was going to turn it into a YouTube video but decided not to.

## How to Install and Run
- Step 1: Clone the repo
- Step 2: Go to the directory tmyDrawingStabilzier in your terminal
- Step 3: type `dotnet run`
- Step 4: DONE!

## Image tracing (Drawing Suite)
1. Run the app with `dotnet run` and select **Image tracing**.
2. Open an image from your computer. PNG transparency is preserved.
3. Adjust opacity and scale; use X/Y to nudge the image or **Place at cursor (3s)** to center it on the cursor after three seconds. The initial scale fits the current monitor; the aspect ratio stays locked.
4. Draw in your usual drawing application underneath the borderless, always-on-top image. It does not accept mouse input or steal focus.
5. **Ctrl + Alt + T** toggles the image if the shortcut is available. The Hide/Show button also works. Close the tracing controls to remove the overlay.

Desktop smoothing remains opt-in with Ctrl + Alt + S. It may affect external mouse drags while enabled; tracing itself does not inject input or install a hook. Pen pressure and tablet-specific input are handled by the drawing application, not the overlay.

Run the existing filter checks and overlay checks with `dotnet run -- --self-test` (tests briefly create a tiny non-activating test window).
