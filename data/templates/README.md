# Map templates

GBX.NET cannot create a TMNF map from nothing, so the builder loads a real map of the
same environment, removes all its blocks and places ours (decision 30). One template
per environment: `<Environment>.Challenge.Gbx`.

| File | Source | Notes |
|---|---|---|
| `Stadium.Challenge.Gbx` | The user's reference map "TMMakerTest" (author superracer911), also kept unchanged as `testdata/reference-stadium.Challenge.Gbx` | TMNF 2.11.25, Stadium, 32×32×32, 6 blocks, no password. |
