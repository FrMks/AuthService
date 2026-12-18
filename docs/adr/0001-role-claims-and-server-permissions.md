# Put role claims in access tokens and resolve permissions on the server

AuthService records role membership when it issues an access token. The server resolves permissions using its current role-to-permission matrix. Matrix changes can take effect for an existing token, and permission checks can run without a database lookup of role membership. Changes to an account’s roles take effect for Bearer permissions after refresh or sign-in issues a new token.

Embedding permissions in the token would require a new token after a matrix change. Looking up current membership on every permission check would make role changes immediate and add a database dependency to every protected request.
