# SOM — Slicura's Opti-Machine

Lični optimizator Windowsa (**SOM**) i custom Start meni (**MojStart**). Obje aplikacije su WPF (C#), jedan `.exe`, bez instalacije, rade kao administrator.

Ovaj repozitorij uvijek sadrži najnoviju verziju obje aplikacije.

## Sadržaj

- **`SOM/`** — Slicura Opti-Machine (`SOM.exe`). Optimizacija, čišćenje, performanse uživo (CPU/GPU/RAM/disk, temperature, brzina interneta), alati (servisi, programi, planovi napajanja, test diska), profili, historija promjena.
  - Treba `SOM.exe.config` i priložene `.dll`-ove (LibreHardwareMonitor + facade biblioteke) pored `SOM.exe`.
- **`MojStart/`** — custom Start meni (`MojStart.exe`).

## Pokretanje

1. Skini folder aplikacije (`SOM/` ili `MojStart/`).
2. Pokreni `.exe` (traži administratorska prava).
3. Za rad bez UAC prompta i Win-tipku: registruj zakazane zadatke priloženim `registruj-*.cmd` (pokreni kao administrator) — jednom.

## Build iz izvora

Svaka aplikacija ima `src/build.sh` (kompajlira sa `csc.exe` iz .NET Framework 4.x, x64). Pokreni `bash src/build.sh` iz foldera aplikacije.

---
*Napomena: izvorni kod i skripte sadrže apsolutne putanje za okruženje autora.*
