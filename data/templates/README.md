# Map templates

GBX.NET cannot create a TMNF map from nothing, so the builder loads a real map of the
same environment, removes all its blocks and places ours (decision 30). One template
per environment: `<Environment>.Challenge.Gbx`.

| File | Source | Notes |
|---|---|---|
| `Stadium.Challenge.Gbx` | GBX.NET test files: `Tests/GBX.NET.Tests/Files/Gbx/CGameCtnChallenge/GBX-NET 2 CGameCtnChallenge TMF 001.Challenge.Gbx` (github.com/BigBang1112/gbx-net, map author: bigbang1112) | TMNF 2.11.25, Stadium, 32×32×32, 49 blocks, password-protected. **Interim**: the GBX.NET repo states no license for its test files; replace with the user's own reference map (plan task 1.1). |
