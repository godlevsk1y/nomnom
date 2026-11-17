# Account deletion preserves content without transferring authorship

Users delete their own Accounts; deletion preserves products, dishes, and recipes they created or last edited.
After a 14-day retention period, background cleanup removes the Account, its Profile, and its sign-in data.
This retention period is 336 hours from soft deletion.
A login remains reserved until permanent deletion; a new Account may then reuse it without inheriting the previous Account's authorship.
This separates authorship from reusable logins; identifying authors through their login would attach preserved content to an unrelated Account.
Catalog asynchronously clears author and last-editor associations after permanent Account deletion, while preserving records and last modification times.
From soft deletion onward, the interface displays “Удалённый пользователь” for those associations even while cleanup is delayed.

The first version provides neither Account restoration nor a restoration endpoint.
The retention period delays permanent deletion but does not provide a restoration window.
This replaces the earlier 30-day retention and Administrator-driven restoration workflow.
