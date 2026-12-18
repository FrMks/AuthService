# AuthService glossary

- **Account** is a registered identity that can sign in and hold roles.
- **Role** is a named grouping assigned to an **Account**, such as `User` or `Admin`.
- **Permission** names an action an **Account** may perform, such as `users.view`. An account combines the permissions granted by its **Roles**.
- **First admin bootstrap** grants `Admin` to a configured, active **Account** with a confirmed email when the system has no administrator.
- **Access token** is a short-lived credential that identifies a signed-in **Account** and carries its **Roles** as of issuance.
- **Refresh session** is a sign-in session that allows the **Account** to obtain a new **Access token**.
