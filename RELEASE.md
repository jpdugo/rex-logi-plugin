# Release checklist

Open items, then the steps for every release. Tick items off as they are done.

This plugin started from the Herdr App plugin, itself started from the herdr
TUI plugin ([herdr-logi-plugin](https://github.com/niklasberglund/herdr-logi-plugin),
MIT). Parts of its code are carried over; `LICENSE` keeps that project's
copyright line next to this one's.

## Before 0.1.0

- [ ] Create `github.com/jpdugo/rex-logi-plugin` and add it as the remote. The
      manifest and README URLs match that name.
- [ ] Push; CI passes on GitHub. Watch the first run for `NU1004`: the lock
      files were made on macOS; if Ubuntu disagrees, regenerate them there.
- [ ] Once `fix/ci-hardening` is merged into `main`, turn on Settings →
      Actions → General → "Require actions to be pinned to a full-length
      commit SHA". Not before: `main`'s workflows still use `@v4` tags until then.
- [ ] After the first Monday, check that Dependabot found the four projects
      (Insights → Dependency graph → Dependabot).
- [ ] Coexistence: the plugin loads next to the Herdr App plugin.
- [ ] Hardware pass with Rex running: all three groups render, ring colours,
      labels, a status change reaching a key within two seconds, a press on an
      agent in another session with Remote Control on and off, the offline ring
      with the server stopped, and a press with the Rex app closed.
- [ ] Clear the README's "Not yet verified live" list, or record what stays
      unverified as a known limit.
- [ ] Date the changelog entry, tag `v0.1.0` and release it with
      `RexKeypad_0.1.0.lplug4` attached.

## Before marketplace submission

- [ ] Download the latest release asset and install it by double-clicking,
      with the dev link removed (`dotnet clean src/RexKeypadPlugin`). Confirm
      the installed copy works on its own, then uninstall it from Options+ and
      relink.
- [ ] Take a photo of the keypad showing live tiles for the listing (and the
      README).
- [ ] Add repo topics: `rex`, `logitech`, `logi-actions-sdk`, `mx-keypad`,
      `mx-creative-keypad`, `claude-code`, `codex`.

## Marketplace submission

- [ ] Submit at https://marketplace.logi.com/contribute: accept the developer
      agreement, upload `RexKeypad_<version>.lplug4`, and fill in the listing.
      - Description: the README intro.
      - Detail page description: markdown, 500 characters max including
        markup. Summarise the intro, the ring colours, the three key groups,
        requirements and privacy; link the README for the rest. Check the
        length with `wc -m`.
      - Release notes: markdown. For the first marketplace release, describe
        the whole plugin as "First release"; after that, the changelog
        entries since the last marketplace version. Keep them under 500
        characters in case the same limit applies.
      - Privacy statement: the README's "Privacy" section.
      - Homepage, support and license URLs: as in the manifest.
      - Reviewer notes: macOS only; needs Rex running locally; with the Rex
        server stopped every key shows the dark red dotted offline ring. Ask
        them to confirm `MxCreativeKeypad`. Needs Logi Plugin Service 6.4+.
        The manifest's commented-out `#pluginFolderWin` line marks it
        macOS-only (confirmed by Logitech).
- [ ] Review takes about ten working days. If there is no reply, email
      marketplace@logitech.com.
- [ ] After approval, add the marketplace link to the README's Install section.

## Every release

1. Bump `version` in `package/metadata/LoupedeckPackage.yaml`; the build reads it from there.
2. Move the Unreleased notes in `CHANGELOG.md` under the new version with today's date.
3. `CI=true dotnet test RexKeypad.slnx`.
4. Commit, tag `vX.Y.Z`, push the commit and the tag.
5. Check the GitHub Release and its `RexKeypad_X.Y.Z.lplug4` asset. Once the
   repository is public, also check its provenance:
   `gh attestation verify RexKeypad_X.Y.Z.lplug4 -R jpdugo/rex-logi-plugin`.

If `publish` fails, the built package stays as an artifact for 7 days, so
"Re-run failed jobs" works within that time. After it, use "Re-run all jobs",
which builds again from the tag.

When the repository goes public, add a tag ruleset so only you can create
`v*` tags, and a protected `release` environment with you as required
reviewer on the `publish` job. Neither is available to private repos on the
free plan.

A new LogiPluginTool version goes in `.github/scripts/install-logiplugintool.sh`,
with its SHA-512 (the script says how to get it). A new .NET SDK goes in
`global.json`; Dependabot proposes it.
