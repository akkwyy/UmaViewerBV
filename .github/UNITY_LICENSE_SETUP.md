# Unity license setup for GitHub Actions

This repository uses `game-ci/unity-builder@v4`. The activation workflow only creates a Unity manual activation file; it does not store or upload a license.

## Personal license

1. Open **Actions → Acquire activation file → Run workflow**.
2. Download the generated `.alf` artifact after the workflow finishes.
3. Open <https://license.unity3d.com/manual>, upload the `.alf` file, and download the generated `.ulf` license.
4. In **Settings → Secrets and variables → Actions**, create:
   - `UNITY_LICENSE`: the complete contents of the `.ulf` file.
   - `UNITY_EMAIL`: the email address associated with the Unity account.
   - `UNITY_PASSWORD`: the Unity account password.
5. Sign out of Unity Hub after copying the `.ulf` file so the local Personal license seat is released before CI uses it.

## Professional license

Create the same email/password secrets and add:

- `UNITY_SERIAL`: the Unity Plus or Pro serial supplied by Unity.

Do not commit `.alf`, `.ulf`, passwords, serials, keystores, or any other credentials. The build workflow reads them only from GitHub Actions secrets.

Reference: <https://game.ci/docs/github/activation/>
