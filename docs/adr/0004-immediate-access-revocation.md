# Immediate access revocation across backend services

After confirmed session revocation or a role change, all backend services enforce the new access state for new requests; previously authorized operations may complete.
The owner chose immediate enforcement over continued availability based on stale access decisions.
If the server cannot check current access, it temporarily rejects the request without ending the session; token formats and coordination mechanisms remain undecided.
