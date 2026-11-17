# Independent permanent photo cleanup

Catalog may permanently delete a dish after its ingredient list and recipes are removed, without waiting for Photos to permanently delete its file.
The owner chose independent cleanup so a Photos outage does not delay permanent dish deletion.
Photo cleanup resumes after recovery even if the dish record no longer exists; the minimum retention period and coordinated hiding requirements still apply.
Catalog preserves the cleanup instruction independently of the dish record so a restart or Photos outage cannot lose the remaining work.

This replaces the earlier requirement to retain the hidden dish record until permanent photo removal completes.
The owner confirmed the change in the [service responsibility discussion](https://github.com/godlevsk1y/nomnom/issues/14).
