# CANable-MKS Bootloader Tool v1.9

This Windows utility enters the STM32 ROM bootloader by sending `DFU_DETACH`,
then uses **STM32CubeProgrammer CLI** to download and verify the firmware and
to run `GO 0x08000000` to start the application.

The UI keeps a progress bar visible during flashing, shows the percentage on
the right, and displays the current USB connection mode (normal firmware or
STM32 Bootloader).

## Prerequisites

- Windows 10/11 x64. .NET Framework 4.8 is included with the OS; no .NET SDK is
  needed to run the released executable.
- **STM32CubeProgrammer must be installed.** The tool calls its CLI at:

  ```text
  C:\Program Files\STMicroelectronics\STM32Cube\STM32CubeProgrammer\bin\STM32_Programmer_CLI.exe
  ```

  STM32CubeProgrammer also installs the ST driver required by the bootloader
  interface (`VID_0483&PID_DF11`). The normal firmware interface
  (`VID_1D50&PID_606F`) binds WinUSB automatically on Windows 10/11.

Supported firmware formats: `.bin`, `.hex`, `.srec`, `.s19`, `.elf`, `.stm32`,
`.tsv`. For `.bin`, the download address `0x08000000` is supplied explicitly;
other formats use the address embedded in the file.

## Usage

1. Run `CanableBootloaderTool.exe` (download it from GitHub Releases or build it
   yourself).
2. Click **浏览...** and select the firmware. Only the file name is shown in the
   text box; hover over it to see the full path.
3. Click **进入 Bootloader**. Wait until the connection label shows
   `STM32 Bootloader (VID_0483&PID_DF11)`.
4. Click **刷写固件**. The progress bar stays visible, shows the percentage on
   the right, and remains at `100%` after a successful flash.
5. Click **正常启动**. The device re-enumerates and the connection label returns
   to `CANable-MKS 正常固件 (VID_1D50&PID_606F)`.

Do not unplug the device while flashing.

## Build (developers)

```powershell
dotnet build .\CanableBootloaderTool.csproj -c Release -o .\build\CanableBootloaderTool_1.9
```

The output contains `CanableBootloaderTool.exe` and
`CanableBootloaderTool.exe.config`. Build outputs are ignored by git.

## Release tagging

This directory is an independent git repository. After committing a release,
create an annotated tag so the exact source state is recoverable:

```powershell
git tag -a v1.9 -m "CANableBootloaderTool v1.9"
git push origin v1.9
```

The outer `candleLight_fw` repository tracks firmware only; tool versions are
tagged here with `vX.Y`.

## License

MIT. See `LICENSE`.
