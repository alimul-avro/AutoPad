# Releasing AutoPad

Installed copies update themselves only to a release that is signed with the project's own key.

1. Raise the version in `src/UpdateChecker.cs`, and describe the changes.
2. Push the tag `v<version>`. GitHub builds AutoPad and creates a **draft** release.
3. On the PC that holds the keys, add a last line to `SHA256SUMS.txt`: `signature <base64>`. It is the raw 64-byte ECDSA
   P-256 signature (r, then s) over the SHA-256 of everything before that line, with line feeds only. Upload the file again.
4. Write the release notes, because AutoPad shows them. Then publish the draft.

Keep these file names. Installed copies look for them: `AutoPad.exe`, `AutoPad-v<version>-win64-portable.zip` and `SHA256SUMS.txt`.
