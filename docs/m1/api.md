# M1 API and authentication handoff

All routes below are prefixed `/api/v1`. Nine assigned operations plus one CSRF helper are present in the supplied source.

| Method and path | Access | Request / response |
|---|---|---|
| POST /accounts | Public, CSRF | phone, password; 201 id/phone/role; 400 invalid, 409 duplicate |
| POST /sessions | Public, CSRF | phone, password; 200 id/phone/role and session cookie; 401 invalid |
| GET /sessions/csrf | Public | 200 token and antiforgery cookie |
| GET /wallet | Customer/Agent | 200 available, held, currency; 404 missing wallet |
| GET /wallet/transactions | Customer/Agent | page=1, pageSize=20; 200 page/pageSize/items; 400 invalid pagination |
| POST /wallet/top-ups | Customer/Agent, CSRF | amount, source, optional customerAccountId; GUID Idempotency-Key; 200 transactionId; 400/403/409 |
| PATCH /admin/accounts/{id}/verification | Admin, CSRF | isVerified; 204; 400/404 |
| PUT /admin/limits | Admin, CSRF | minimum, maximum, basicDaily, verifiedDaily, maxAttempts, windowSeconds, blockMinutes; 204 or 400 |
| POST /support/accounts/{id}/block | Support, CSRF | 204; 400/404 |
| POST /support/accounts/{id}/unblock | Support, CSRF | 204; 400/404 |

Protected routes may return 401 or 403. Transaction items contain transactionId, paymentId, operation, at, availableChange, heldChange. Card source=0, AgentCash=1 (numeric values used by the HTTP test; confirm string-enum configuration in integrated host).

## Reproducible local login sequence

Use an HTTP client with a cookie jar. GET /sessions/csrf, retain cookies and send returned token in X-CSRF-TOKEN. POST /accounts with synthetic JSON `{"phone":"01012345678","password":"TestPassword123!"}`. POST /sessions with the same credentials. Retain PayLink.Session cookie, refresh CSRF token after login. POST /wallet/top-ups with a new GUID Idempotency-Key and `{"amount":500,"source":0}`. GET /wallet should show available 500 and held 0 for a new wallet. This is the sequence exercised by the isolated HTTP test. Never use real credentials.

Claims: NameIdentifier is account UUID; roles Customer, Agent, Admin, Support. Public signup only creates Customer. Privileged synthetic accounts must be seeded locally using the password hasher and appropriate profiles; a standalone seed command is not verified in this snapshot. Coordinate with M3. Cookie is HttpOnly, SameSite Strict, 30-minute lifetime, Secure when HTTPS. Integrated OpenAPI examples and host configuration still need verification with M4.
