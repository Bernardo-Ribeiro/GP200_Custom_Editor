# Known limits

- Custom requires the matching negotiated USB capabilities. The capability mask does not prove the complete hash or identity of installed firmware.
- Physical EXP and clock settings can change live values during import. The editor stages the assigned BASE values and patch tempo before STORE and checks readback. Keep the expression pedal still during import. A failed verification can occur after preset replacement. Inspect the destination and retain the backup before retrying.
- CHAIN+FX has no dedicated MXE1 flag. The editor recognizes the tested full capability mask `0x2FFFF` or an existing valid loop tag. BranchPan alone does not enable these modes.
- Offline Scene files preserve the original Scene bank. Changes to block order, routing topology or algorithms require restoring the original layout or exporting a preset without Scenes.
- Save in the active position uses native STORE, but the host does not fully verify persistent SC10 by reloading A–D after every in-place save.
- Multi-position writes are not atomic; errors do not imply automatic rollback. Retain the reported backup and inspect the actual device before retrying.
- Native NAM loading requires recovery protection and a free/unselected destination. One selected NAM block maximum, including bypassed blocks; 32 stored models.
- Local BIN/manifest NAM inventory was removed. Installed names are read over USB.
- Original manufacturer illustrations, official chain icons and generated WAH images with visible brand marks are omitted. Other effect illustrations are included where project-created artwork exists; text fallbacks remain functional for missing images.

Firmware update and factory reset are outside the application scope. This publication does not include hardware diagnostic commands or claim audio-equivalence certification.
