# Account deletion preserves content without transferring authorship

Account deletion preserves dishes and recipes; after a 30-day retention period, background cleanup removes the Account, its Profile, and its sign-in data.
This retention period is 720 hours from soft deletion.
A login remains reserved until permanent deletion; a new Account may then reuse it without inheriting the previous Account's authorship.
This separates authorship from reusable logins; identifying authors through their login would attach preserved content to an unrelated Account.

An Administrator can restore an Account until background cleanup actually removes its record, even after the 30-day retention period.
The owner chose this boundary to simplify implementation rather than require a separate restoration deadline.
Restoration preserves the Account's identity and restores its displayed authorship; deleting it again starts a new retention period.
If restoration succeeds first, competing cleanup cannot delete the active Account; if permanent deletion completes first, restoration fails.
