# GP200 Custom Editor

Independent Windows editor for the Valeton GP-200.
Choose **Stock** or [**Custom**](https://github.com/Goaltoday/GP-200-FIRMWARE-MODS) in **Settings → Device profile**. Available controls depend on the firmware and preset.
This project is not an official Valeton product and is not endorsed by the hardware manufacturer.
**Yes, it's vibecoded, but with a lot of human effort...**

**NEW FUNCTIONS ARE ONLY AVAILABLE WITH THE CUSTOM FIRMWARE!!**


<img width="1349" height="872" alt="image" src="https://github.com/user-attachments/assets/20e8a7c1-31bc-4ddb-8114-2d00b086231e" />



## Features

- Live effect editing, parameters, bypass, insert-based block ordering, Undo/Redo and double-click reset.
- Preset library, Save and Save As, import/export, backup and verified device readback.
- With CHAIN enabled, open **Patch Setting → FX Loop** to choose **CHAIN+FX Series** or **CHAIN+FX Parallel** on the Custom 0.8.2 profile (`0x2FFFF`) or presets already tagged for CHAIN+FX. Drag SEND and RETURN in the chain. Click **Save** to apply the pending routing to the GP-200. Switching back to a normal Series or Parallel loop cancels pending CHAIN+FX edits.
- Auto CAB Match in **Settings → General** with Custom 0.8.2 AutoCab R2. The pedal chooses the CAB for an interactive AMP selection. The editor reads the resulting model and controls. Undo, redo and restore use explicit selections. Turn Auto CAB Match off to keep a manually selected CAB or user IR.
- In Scenes mode, click the active Scene again to return to BASE on supported firmware. Click another Scene to switch directly. Capture and Save remain separate actions.
- Open and export Custom `.gpscene` files offline. Keep the original block layout to retain Scenes. For a different layout, export a `.prst` without the Scene bank.
- A-Chorus shows **Stereo In** when the preset or connected firmware reports the extended parameter layout.
- Native NAM loading to 32 stored slots, maximum one selected NAM block per preset, including bypassed blocks.
- NAM→CLO SnapTone conversion with Tone Match, optional corrective IR and Convert only.
- IR loading.


**Firmware updates and factory reset are excluded**

## Hardware checks with Custom 0.8.2

On a GP-200, the editor imported Dual AMP and verified the stored tempo, BASE and all four Scenes after reloading the preset. Separate Series and Parallel saves retained SEND, RETURN, branch pans, CHAIN settings and the Scene bank. The test preset was restored and reloaded. These checks cover saved data. See [known limits](docs/LIMITATIONS.md) for other configurations.

## Images

The source includes AI images in order to not distribute all original images.
You can copy from the Valeton official images or create yours.

## Download.
You can build it from the code or download from release.

https://github.com/Goaltoday/GP200_Custom_Editor/releases/



