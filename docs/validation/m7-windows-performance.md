# Windows M7 CPU map rerun, 2026-12-24 local

All 18 final offscreen runs passed the [existing gates](../performance/map-rendering.md) on this host.
The [earlier loaded results and ZIP](m7-windows.md) retain their original scope.
No new package, physical presentation, input latency, browser, GPU, Native AOT or Linux measurements here.

## Scope and method

* Baseline `a30ebd01445b445a60e78cc80161396339fe7ebd` and final `3d3d63fb5416c9ecb0b99025ce8a462c8aff1cce` on `codex/m7-windows`. Each pair of reports has matching build identity. The probe records 1,632 source entries per revision.
* Windows 11 Pro 10.0.26300 win-x64, Core i5-14500 (14 cores, 20 logical), 68,372,914,176 bytes RAM, UHD 770 driver 32.0.101.7092, 1920×1080 at 1×, Balanced. Larger dimensions are offscreen backings. Managed Release SDK 11.0.101, runtime 11.0.1, locked App dependencies, Skia CPU default. Same staged DejaVu 2.37 fonts and atlas SHA-256 `9e1ec3b46b32f9926cac43e314ca0cd6a0115195bf474e8986a402323c42d007`.
* No processor override or concurrent builds/tests. Windows Get-Counter reported invalid denominators. Abandoned that gate before any measurements. Instead waited for six seconds of process CPU deltas averaging below 8% of total capacity before each invocation. Baseline cold/dirty started at 1.65%/1.66%, final at 1.64%/0.83%. This estimates load at launch from accessible processes, misses short-lived activity and does not guarantee continuous idleness.
* Separate processes per workload, three runs per size in each. Cold uses 20 resource recoveries per run after admission, with no warmup. Dirty uses 30 warmup and 300 measured changed frames per run. Each revision matched all 180 cold and 2,700 dirty frames against a fresh reference. All samples retained, including stalls. Atlas/font admission in the cold process took 194.33/6.71 ms before and 201.42/5.68 ms after. These are outside frame timings.

## Results

Baseline failed cold p95 once and dirty p95 three times. All dirty p99 checks passed. Final passed all nine cold p95 checks (≤250 ms) and all nine dirty p95/p99 checks (≤16.7/33.3 ms). Values below are nearest-rank milliseconds ordered by run. Raw files retain stage timings and allocation and pause samples.

| Revision | Workload | Width × height, scale | p50 | p95 | p99 | Max |
|---|---|---|---|---|---|---|
| Base | cold-full | 1920×1080, 1× | 105.20 / 93.15 / 92.43 | 307.66 / 115.65 / 115.21 | 365.94 / 116.34 / 119.34 | 365.94 / 116.34 / 119.34 |
| Base | cold-full | 3840×2160, 1× | 164.67 / 166.21 / 169.48 | 184.36 / 189.53 / 182.66 | 198.17 / 191.13 / 204.32 | 198.17 / 191.13 / 204.32 |
| Base | cold-full | 5120×2880, 2× | 164.41 / 160.93 / 169.36 | 180.00 / 185.03 / 188.14 | 189.69 / 192.86 / 203.94 | 189.69 / 192.86 / 203.94 |
| Base | dirty-world | 1920×1080, 1× | 8.10 / 8.35 / 8.37 | 10.22 / 9.36 / 9.39 | 14.10 / 9.58 / 9.86 | 33.04 / 11.07 / 10.86 |
| Base | dirty-world | 3840×2160, 1× | 13.86 / 14.03 / 13.88 | 15.73 / 16.52 / 15.83 | 16.96 / 17.68 / 16.90 | 17.73 / 21.17 / 17.82 |
| Base | dirty-world | 5120×2880, 2× | 17.20 / 17.12 / 17.22 | 20.39 / 20.16 / 20.96 | 21.22 / 21.49 / 22.38 | 23.26 / 21.82 / 28.23 |
| Final | cold-full | 1920×1080, 1× | 111.36 / 94.17 / 92.24 | 144.49 / 109.25 / 104.75 | 211.97 / 109.83 / 106.37 | 211.97 / 109.83 / 106.37 |
| Final | cold-full | 3840×2160, 1× | 166.97 / 161.41 / 169.15 | 178.78 / 175.78 / 181.57 | 178.94 / 176.39 / 190.38 | 178.94 / 176.39 / 190.38 |
| Final | cold-full | 5120×2880, 2× | 171.30 / 168.50 / 166.60 | 187.03 / 184.81 / 182.56 | 187.40 / 186.58 / 191.13 | 187.40 / 186.58 / 191.13 |
| Final | dirty-world | 1920×1080, 1× | 4.55 / 4.68 / 4.65 | 8.08 / 5.65 / 5.45 | 10.08 / 6.78 / 6.13 | 27.54 / 11.03 / 9.73 |
| Final | dirty-world | 3840×2160, 1× | 8.40 / 8.43 / 8.29 | 10.04 / 10.06 / 9.61 | 10.63 / 10.67 / 10.19 | 11.14 / 12.03 / 10.31 |
| Final | dirty-world | 5120×2880, 2× | 10.37 / 10.33 / 10.50 | 12.04 / 11.99 / 12.59 | 12.74 / 12.98 / 13.42 | 15.54 / 14.98 / 18.95 |

## Profile and integration

* Shared `fdf296087f56cfe62135e66d4cb7c4a6c31ac585` starts the guarded CPU damage union at the first changed bounds. Seeding with an empty rectangle at the origin had included the entire intervening area. Keep the existing label margin, saved pixel ring, full fallback and unguarded GPU behavior. MV29 now requires less than one eighth of the viewport while comparing with fresh pixels at fractional zoom and both densities.
* At 5K dirty p95, damage fell from 4,254,340 to 65,184 pixels. Terrain fell from 7.50–7.71 to 4.16–4.47 ms and foreground from 6.03–6.25 to 0.30–0.32 ms. Full blit remains 4.87–5.04 ms versus 4.83–4.91 before. These are individual stage percentiles, not additive. No change to layer population, detail, cache limits or presentation.
* Shared `3d3d63fb5416c9ecb0b99025ce8a462c8aff1cce` requests optimized first compilation for five PNG checksum and filter loops. In the first 1080p cold run ground build p95 fell from 230.38 to 114.36 ms and texture preparation from 339.65 to 115.82 ms. Preparation includes overlapping workers. GC pause p95 was 4.71 then 5.90 ms. Short exploratory cold runs with the repaint fix alone had 1080p maxima 304/745/312 ms, then 214/214/206 with the attributes. A separate process-wide tiering-off diagnostic had a 270 ms maximum. These three-frame diagnostics are noisy and excluded from acceptance. Final runs used normal tiering.
* Neither bottleneck required a Windows-only branch. Linux M7 can evaluate each commit independently. Repeat the matrix and cold/dirty protocols there before generalizing. The table compares both changes together.

## Reproduction

Use the [Windows setup](m7-windows.md) and the same staged content. Run from the worktree root with the pinned SDK. The initial fixture generator lacked Pillow and the first matrix invocation failed on missing fixtures. The completed matrix used the previously generated M2 Windows authored cases read-only. For a fresh setup use the [documented Pillow generator](../BUILDING.md). Both solutions formatted, verified and built with zero build warnings/errors. Core passed 4,071 of 4,081 with zero failures and ten opt-in skips (eight video, one audio, one Vorbis). The CPU matrix passed 31 boards, 317 asserted sprite identities and 280 exact presentation comparisons.

```powershell
$env:DOTNET_PROCESSOR_COUNT=$null
foreach ($s in 'OpenCiv2.slnx','solutions/OpenCiv2.App.slnx') {
    dotnet restore $s --locked-mode
    dotnet format $s --no-restore
    dotnet format $s --no-restore --verify-no-changes
    dotnet build $s -c Release --no-restore -m:6
}
dotnet test --project tests/OpenCiv2.Base.Tests -c Release --no-build --no-restore
$probe='tests/OpenCiv2.MapProbe/bin/Release/net11.0/OpenCiv2.MapProbe.dll'
$assets='build/desktop/content/assets'
$fonts='build/desktop/content/fonts'
$cases='../openciv2-cleanroom/build/m2-windows/content/art-cases'
$d="build/rerun-$(git rev-parse --short HEAD)"
New-Item -ItemType Directory $d -ErrorAction Stop
dotnet $probe $assets $fonts "$d/matrix" --matrix $cases
foreach ($mode in 'cold-full','dirty-world') {
    do {
        $t=Get-Date
        $a=@{}
        Get-Process | ForEach-Object { $a[$_.Id]=$_.CPU }
        Start-Sleep 6
        $cpu=(Get-Process | Where-Object Name -ne Idle |
            ForEach-Object { [math]::Max(0,($_.CPU-$a[$_.Id])) } | Measure-Object -Sum).Sum
        $load=$cpu*100/([Environment]::ProcessorCount*((Get-Date)-$t).TotalSeconds)
        "$([datetime]::Now) $load" >> "$d/status.txt"
    } while ($load -gt 8)
    dotnet $probe $assets $fonts "$d/$mode.json" --performance $mode *> "$d/$mode.log"
    if ($LASTEXITCODE) { throw "$mode failed" }
}
```

Local SHA-256 receipts under ignored `build/` follow. The status and console logs sit beside the JSON files.

* `build/idle2/cold-full.json` — `bb0afb1a492900f3074346a636acb801fe87ebcf8d1931978e5a7110220c9b5f`
* `build/idle2/dirty-world.json` — `99934cd7eac5a1330c83b60bff53f143089936489f0122fc8431d25bec89c37f`
* `build/idle3/cold-full.json` — `fb2e50e27cbf86f86b5b5b866d5762fef9bed70830a655db6147bfa19d9c0046`
* `build/idle3/dirty-world.json` — `5dc144308f33f7587d3f00cc8fdf4327f42f5934f4e5e7a56fef30d489493e9f`
