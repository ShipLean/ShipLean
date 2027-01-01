# Backup file format

ShipLean's backups use the `SLBK1` format of the [ShipLean.Backups](https://github.com/ShipLean/backups) package. Its
[format page](https://github.com/ShipLean/backups/blob/main/docs/backup-file-format.md) describes the object names,
the encryption byte by byte, what is inside a database backup and a file copy, and how to decrypt a file by hand.

In ShipLean's backups the product name is `shiplean`, a database backup (`database/….dump.slbk`) holds a `pg_dump`
custom-format file, and each attachment (`attachments/g<n>/<blob key>.slbk`) is a file copy.
