# Unity project recovery

Run these commands in PowerShell 7 from the connector folder. Close the project and stop file edits first. Choose a local drive and keep the backup outside the project. Available space must accommodate a full new copy.

```powershell
./recovery.ps1 -Project 'D:\Unity\Example' -Backup 'D:\Backups\Example-01.zip'
./recovery.ps1 -Restore 'D:\Backups\Example-01.zip' -Destination 'D:\Unity\Example-Recovered'
```

The backup includes files in Assets, Packages and ProjectSettings, including hidden files and metadata. It omits unsaved changes, nested empty folders, Library, user preferences, version control history and external dependencies such as local packages outside the project. The script refuses a Unity lock file and linked folders. Check and close all editors yourself because absence of a lock does not guarantee a consistent snapshot.

Recovery creates a new sibling of the original project recorded in the manifest. It never overwrites a destination. It checks paths, duplicate names, sizes and SHA-256 hashes before publishing the recovered copy. A failure can leave a uniquely named .partial file or folder. Inspect that staging path manually before cleanup. Keep the original until you have opened and verified the copy in the matching Unity version.

Use only archives you created and trust. Hashes detect accidental corruption. They do not authenticate the archive or prevent execution of untrusted editor scripts when opening a project. Keep archives private and respect the licenses for project assets.

## From the connector

project_backup and project_recover require PowerShell 7 (pwsh.exe on PATH), a full original project path and args containing a short name and confirm=true. Use a trusted local project and archives you created. No scene parameter is needed. A backup named Test next to a project called Demo creates Demo-backup-Test.zip. Recovery extracts to Demo-backup-Test-restored. These tools never automatically close Unity or launch the restored project. Large projects can exceed the client timeout. Check for completed or partial outputs before retrying.
