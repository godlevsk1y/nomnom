# Account deletion, retention, and login reuse

Users can delete their own Accounts.
Deleting an Account preserves catalog records and their last modification times.
After a 14-day retention period, background cleanup removes the Account, its Profile, and its sign-in data.
This retention period is 336 hours from soft deletion.
A login remains reserved until permanent deletion. A new Account may then reuse it.

The first version provides neither Account restoration nor a restoration endpoint.
The retention period delays permanent deletion but does not provide a restoration window.
This replaces the earlier 30-day retention and Administrator-driven restoration workflow.
