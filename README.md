# CANable-MKS Bootloader Tool v1.9

This Windows utility enters the STM32 ROM bootloader by sending `DFU_DETACH`,
then uses **STM32CubeProgrammer CLI** to download and verify the firmware and
to run `GO 0x08000000` to start the application.

The UI keeps a progress bar visible during flashing, shows the percentage on
the right, and displays the current USB connection mode (normal firmware or
STM32 Bootloader).

The CLI is expected at:

```text
C:\Program Files\STMicroelectronics\STM32Cube\STM32CubeProgrammer\bin\STM32_Programmer_CLI.exe
```

Supported firmware formats: `.bin`, `.hex`, `.srec`, `.s19`, `.elf`, `.stm32`,
`.tsv`. For `.bin` the download address `0x08000000` is supplied explicitly;
other formats use the address embedded in the file.

The tool targets .NET Framework 4.8 (included with Windows 10/11) and requires
STM32CubeProgrammer to be installed. The normal firmware interface
(`1D50:606F`) binds WinUSB automatically; the bootloader interface
(`0483:DF11`) requires the ST driver installed with STM32CubeProgrammer.

## Build

```powershell
dotnet build .\tools\CanableBootloaderTool\CanableBootloaderTool.csproj `
  -c Release -o .\build\CanableBootloaderTool_1.9
```

## Release tagging

This directory is an independent git repository. After committing a release,
create an annotated tag so the exact source state is recoverable:

```powershell
git tag -a v1.9 -m "CANableBootloaderTool v1.9"
git push origin v1.9
```

The outer `candleLight_fw` repository tracks firmware only; tool versions are
tagged here with `vX.Y`.
