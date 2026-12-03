# Advantech Common Motion - PCI-1203 EtherCAT Commission Failure

## Environment
- **Host**: Windows 10 Pro 19045, DESKTOP-0MSVMTF
- **Card**: PCI-1203-06AE (Advantech, M0). Device manager: "PCI1203 Series Motion Device", Class "Advantech Common Motion Card", Status OK
- **Service**: `PCI1203` Running, `C:\Windows\system32\drivers\PCI1203s.sys` v6.1.7600.16385, provider Advantech
- **SDK installed**: "Advantech Common Motion Driver & Utility version 20260424" (in Programs & Features, install date 20260527). `unins000.exe` present. `ADVMOT.dll` v2.0.15.2 in System32 and `C:\Program Files (x86)\Advantech\Common Motion\Public\`
- **Slaves on bus**: 4 × Inovance SV630NS2R8I daisy-chained on Ring 0 (Motion ring). All drives show `rY` (ready) on their LED display after power-cycle. Firmware (read via InoDriverShop/USB on one drive): H01.00 MCU sw=1042.1, H01.01 FPGA sw=6001.0
- **ESI**: `SV630_1Axis_ESI.xml` imported into Common Motion Utility DevRepository — verified present in `Cache\EsiFiles\` and `EthercatDeviceCache`. VendorId=0x00100000, ProductCode=0x000C0112, RevisionNo=0x00010000

## Symptom
- `Acm_DevOpen(0x62000000, &handle)` returns **0x83000002 "Failed to open main device, subordinate devices are not ready"** repeatedly across 12+ retries with 800-3000ms delays
- Handle IS returned (non-zero), but cannot be used with master operations
- Common Motion Utility: clicking the card node only shows the error popup; no device tree appears, no Scan/Commission menu is reachable

## Master-side fingerprint (read via property API on the failed-open handle)
- `FT_ECAT_Version` = **0x0100000A** (EtherCAT master stack loaded and reporting version)
- `FT_DevSupportAxesCount` = **6** (firmware capability)
- `FT_MasCyclicCnt_R0` = **4** — Master reports 4 slaves on Ring 0 (link-layer count is correct)
- `FT_MasCyclicCnt_R1` = **0**
- `Acm_DevGetMasInfo(handle, ring=0, ...)` returns **SlaveIDs = 0, 0, 0** with SlaveCount=4 — master sees 4 devices but has NOT performed address assignment (no station addresses written to slaves)
- `Acm_MasGetComStatus(handle, 0, ...)` returns **0x80000005 "Invalid handle"** — the failed-open handle cannot drive master ring operations
- `mAcm_DevGetMasStates` is **EntryPointNotFound** in this ADVMOT.dll v2.0.15.2
- `FT_DevAxesCount` and `FT_DevFunctionMap` cause **AccessViolation** (must use `legacyCorruptedStateExceptionsPolicy` to recover)

## Mapping-file state (master "commissioned" data store)
Directory: `C:\Users\desktop\AppData\Roaming\Advantech\MotionNavi\AdvMotMappingFile\`
- All 17 `ACM_*.dat` files are **0 bytes** (created blank 2026-05-20, never populated):
  ACM_RingFile_address.dat, ACM_AxisFile.dat, ACM_DeviceFile.dat, ACM_DI/DO/AI/AO/Cnt/GroupFile, ACM_GMFile, ACM_MDAQFile, ACM_MPGFile, ACM_ObjCntFile, ACM_ObjFile, ACM_OSCFile (all 0 B)
- `Acm_DevSaveMapFile(handle, ...)` succeeds and writes a 13-byte file containing **`<PCI1203 />`** (empty XML root) — confirms master has zero internal config

## APIs that fail to recover commission
| API | Result | Notes |
|-----|--------|-------|
| `Acm_LoadENI(handle, eni_xml)` | **0x80000054 "Function is not supported"** | Despite native string `"Invalid ENI(EtherCAT network information) file"` present in DLL |
| `Acm_DevLoadConfig(handle, ...)` | **AccessViolation crash** | |
| `Acm_DevLoadMapFile(handle, eni_xml)` | ret 0x0 Success | `ACM_*.dat` unchanged — `LoadMapFile` is I/O-point mapping (DAQ), not EtherCAT |
| `Acm_DevECATOpen(0x62000000, R0=4, R1=0, 10000, &h)` | **0x80000042 "Failed to open file"** | handle=0; tries to read a config file that doesn't exist |
| `Acm_DevReOpen(handle)` | 0x83000002 | Same as DevOpen |
| `Acm_DevOpen_Internal` (P/Invoke) | EntryPointNotFound | PE export table parse confirms: 818 exports, no `_Internal` variant (string in DLL was a log literal) |

## Common Motion Utility behavior
- `Common Motion Utility.exe` launches and shows the card node `PCI-1203-06AE (M0)`. Expanding the node yields **no child nodes**. Clicking the card → `Acm_DevOpen` → fails 0x83000002 → no tree, no panel, no Scan menu.
- The internal code path is: `ECATCardTag.CreateSubTreeNode` → `EtherCATScanner.ScanMaster(ring, name, deviceInfo)` → `MotionDevice.GetMasInfo` (which wraps `mAcm_DevGetMasInfo`). But ScanMaster is only reachable AFTER `MotionDevice.Open()` succeeds, which it cannot.
- `FormConfigSelection` (with `panel_LoadFromDevice` and `panel_LoadConfigFromFile` buttons) exists in the assembly but has **no caller anywhere in the binary** — appears to be dead code from an older workflow.
- Standalone `EthercatTool.Program.Main()` (embedded in `EthercatTool.dll`) launches an ENI editor outside the Utility. User created a valid ENI (4 slaves, default Sm=2 → RxPDO 0x1600 (3 entries: 0x6040, 0x607A, 0x60B8), Sm=3 → TxPDO 0x1A00 (7 entries), DC CycleTime0=500µs, Master Cyclic 500µs) and saved to `ConfigFiles\eni.xml`. **This eni.xml is not read by the master or by Acm_DevOpen** — the Utility/master only consumes `AdvMotMappingFile\ACM_*.dat`.

## Chicken-and-egg conclusion
- Master needs commissioned `ACM_*.dat` files to bring the ring up at DevOpen.
- The only known way to populate `ACM_*.dat` is `MapTableFile.Save()` from inside Common Motion Utility, which requires a successful `DevOpen` → `ScanMaster` → `BuildDeviceTree` → user-driven save.
- All probed API paths that could break the loop (`LoadENI`, `DevECATOpen`, `DevLoadConfig`, `DevOpen_Internal`) are either not-supported, not-exported, or crash.
- `srv_advBoardID` service is installed but Stopped/Disabled. `AdvVirtualMotionCardSvc.exe` is not present in the install (this used to be part of older Common Motion releases).

## Questions for support
1. With `FT_MasCyclicCnt_R0=4` (link-layer scan succeeds) but `SlaveIDs={0,0,0}` (no address assignment), what is `DevOpen` waiting on that constitutes "subordinate not ready"? Is there an `ENI` template the master expects to find at install time but is missing?
2. Why does `Acm_LoadENI` return "Function not supported" on PCI-1203 when the DLL has error strings referring to ENI files? Is there a card-specific ENI path or a feature flag that gates it?
3. Is `AdvVirtualMotionCardSvc.exe` required for the "scan/commission" UI in `Common Motion Utility.exe`? The build dated 20240424 in the 20260424 installer does not appear to install this service.
4. Is there a documented procedure to manually pre-populate `AdvMotMappingFile\ACM_RingFile_address.dat` (the format appears to be XML with `<PCI1203>` root) for offline commission?
5. **Does PCI-1203 officially support third-party EtherCAT servo drives (Inovance SV630N, Vendor 0x100000)?** The Common Motion API User Manual Ed.1-D1 Section 7.2.1 explicitly states "The PCI-1203 supports ADAM-5000/ECAT EtherCAT slaves." All code examples in `Examples_EtherCAT\` target ADAM-5000/ECAT. The ESI for SV630N (`SV630_1Axis_ESI.xml`) was imported via DevRepository and appears in `EthercatDeviceCache.xml` (VendorId=0x00100000, ProductCode=0x000C0112, Revision=0x00010000), but DevOpen still fails. Is there a vendor whitelist in the master firmware, or do we need a specific procedure for non-Advantech slaves?

## Build artifacts (probes, source included)
All in `D:\MotorControl\Advantech_Debug\`:
- `advprobe.exe/.cs` — minimal DevOpen + property read
- `advprobe9.exe/.cs` — read AL/CiA402 state per drive via SDO
- `advprobe11.exe/.cs` — read ESC register 0x0130/0x0134/0x0120
- `advprobe12.exe/.cs` — DevECATOpen
- `advprobe13.exe/.cs` — master version property
- `advprobe14.exe/.cs` — LoadENI + LoadConfig + LoadMapFile + SaveMapFile
- `advprobe15.exe/.cs` — ECATOpen + SaveMapFile inspect (`<PCI1203 />` 13 B output)
- `advprobe16.exe/.cs` — Acm_DevOpen_Internal 8 signature variants (all EntryPointNotFound)
- `enitool_launch.exe/.cs` — standalone launcher for `EthercatTool.Program.Main`
- `inspect_cfgdir.exe/.cs` — locate `GetConfigDirectory()`
