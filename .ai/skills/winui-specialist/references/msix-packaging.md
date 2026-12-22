# WinUI 3 MSIX Packaging

Packaging, signing, CI/CD, and packaging troubleshooting. Load this when producing a distributable MSIX or fixing a package-install failure.
---


## MSIX Packaging

```powershell
# Build release
.\BuildAndRun.ps1 /p:Configuration=Release -SkipRun

# Generate dev certificate (one-time, matches manifest Publisher)
winapp cert generate --manifest .

# Trust certificate (one-time, requires admin)
winapp cert install ./devcert.pfx

# Package and sign
winapp package <build-output-dir> --cert ./devcert.pfx

# With timestamp (required for production — without it signature expires with cert)
winapp package <build-output-dir> --cert prod.pfx --timestamp http://timestamp.digicert.com

# Self-contained (bundles Windows App SDK runtime)
winapp package <build-output-dir> --cert ./devcert.pfx --self-contained
```

### Key Packaging Rules
- Publisher must match between certificate and manifest `Identity.Publisher` — use `winapp cert generate --manifest`
- `cert install` requires admin elevation
- Default PFX password is `password` — override with `--password`

### CI/CD (GitHub Actions)

```yaml
name: Build and Package
# Sign on release tags only, never on every push: a push-triggered job would read the signing certificate
# for any branch. The job runs in a protected environment (required reviewers and tag rules set in the
# repository settings), which is where the signing secrets live.
on:
  push:
    tags: ['v*']
permissions:
  contents: read
jobs:
  build:
    runs-on: windows-2025
    environment: msix-signing
    steps:
      # This job reads the signing certificate, so every action is pinned to a commit SHA
      - uses: actions/checkout@3d3c42e5aac5ba805825da76410c181273ba90b1 # v7
      - uses: microsoft/setup-WinAppCli@cc8ea9a08b3ee3db43d5aa6bddda4a0e87d800f7 # v0.1
      - name: Build
        run: dotnet build -c Release -p:Platform=x64
      - name: Package
        shell: bash
        env:
          MSIX_SIGNING_PFX_BASE64: ${{ secrets.MSIX_SIGNING_PFX_BASE64 }}
          MSIX_SIGNING_PFX_PASSWORD: ${{ secrets.MSIX_SIGNING_PFX_PASSWORD }}
        run: |
          # Sign with the trusted certificate from secrets, never a generated dev certificate
          echo "$MSIX_SIGNING_PFX_BASE64" | base64 -d > signing.pfx
          winapp package ./bin/x64/Release/ --cert ./signing.pfx --password "$MSIX_SIGNING_PFX_PASSWORD" --timestamp http://timestamp.digicert.com --quiet
          rm -f signing.pfx
      - name: Upload artifact
        uses: actions/upload-artifact@cf430e030ddbb5b0abf93d22962f4752f3646cd9 # v7
        with:
          name: msix-package
          path: "*.msix"
```

### Packaging Troubleshooting

| Error | Solution |
|-------|----------|
| Publisher mismatch | `winapp cert generate --manifest` |
| Certificate not trusted | `winapp cert install ./devcert.pfx` (admin) |
| appxmanifest.xml not found | `winapp init` or pass `--manifest <path>` |
| Package install failed | Trust cert first; remove stale: `Get-AppxPackage <name> \| Remove-AppxPackage` |
