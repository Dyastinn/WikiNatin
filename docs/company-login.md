# Sign in with a company account

Optional. People sign in to the wiki with the account they already have at work, such as Microsoft 365 or Google Workspace. When someone leaves and their company account is closed, they can't sign in to the wiki any more either.

Only Active Directory on your own servers, without Microsoft 365? See [windows-login.md](windows-login.md).

It works with every service that knows OpenID Connect (OIDC). We tested it with Keycloak, not yet with a Microsoft or Google account, so [try it](#4-try-it) before you tell your team.

## 1. What you need

- The wiki on its own address with HTTPS: `PUBLIC_ADDRESS`, or `PublicAddress` without Docker.
- Someone who may add an app at the company login, often the IT department.
- A server that can reach that service over the internet or your network. For Microsoft, that is `login.microsoftonline.com` and `graph.microsoft.com`. The certificate of your own service has to be one that the server trusts.

## 2. Add the wiki at the company login

All of them ask for the address people come back to. It is your own address with `/signin-oidc` after it, exactly:

```
https://wiki.example.com/signin-oidc
```

### Microsoft

1. In the [Microsoft Entra admin center](https://entra.microsoft.com), open "App registrations" and choose "New registration".
2. Choose the accounts of **only your own organization** (single tenant). As redirect address, choose "Web" and fill in the address above.
3. Copy the "Application (client) ID" and the "Directory (tenant) ID" from its page.
4. Under "Certificates & secrets", make a new client secret and copy its **Value**. It is shown once. Write down when it expires: from that day, nobody can sign in with it until you make a new one.

`OIDC_AUTHORITY` is `https://login.microsoftonline.com/`, then the tenant ID, then `/v2.0`.

People need an email in their Microsoft account. Guests from another company can't sign in this way, because that company decides which email they have. Give them a password in the wiki.

### Google Workspace

1. In the [Google Cloud console](https://console.cloud.google.com), make a project, and open "Google Auth Platform".
2. Under "Audience", choose **Internal**, so only people of your company can use it.
3. Under "Clients", make one of the type "Web application". As authorized redirect URI, fill in the address above.
4. Copy the client ID and the client secret.

`OIDC_AUTHORITY` is `https://accounts.google.com`.

### Another service

Such as Keycloak, Authentik or Okta. Make a client for a web application, with a secret and the "authorization code" flow. It has to send the email of people. `OIDC_AUTHORITY` is its "issuer". Opened in a browser with `/.well-known/openid-configuration` after it, it shows a page of settings.

Only use a service where people can't fill in the email of someone else themselves.

## 3. Turn it on

With Docker, add this to `.env`, with your own values. Keep the `'` around the secret, because without them a `$` in it means something else:

```
OIDC_NAME=Microsoft
OIDC_AUTHORITY=https://login.microsoftonline.com/your-tenant-id/v2.0
OIDC_CLIENT_ID=your-client-id
OIDC_CLIENT_SECRET='your-client-secret'
```

```bash
docker compose up -d --wait
```

`OIDC_NAME` is what the button says: "Sign in with Microsoft".

Without Docker, the names are different, and they are already in the settings file. After a change, restart the wiki.

| With Docker | Ubuntu, in `/etc/wikinatin.env` | Windows, in `wikinatin.ini` |
| --- | --- | --- |
| `OIDC_NAME` | `CompanyLogin__Name` | `CompanyLogin:Name` |
| `OIDC_AUTHORITY` | `CompanyLogin__Authority` | `CompanyLogin:Authority` |
| `OIDC_CLIENT_ID` | `CompanyLogin__ClientId` | `CompanyLogin:ClientId` |
| `OIDC_CLIENT_SECRET` | `CompanyLogin__ClientSecret` | `CompanyLogin:ClientSecret` |

With a mistake in it, the wiki doesn't start, and the log says what is wrong.

## 4. Try it

Do this in a private window, so you stay signed in as Admin in the other one. Choose the button on the sign-in page. You come back signed in, with the name and roles you already had.

Then let every Admin sign in once this way. That connects their account, so nobody else can.

## 5. How it works for people

- **An Admin still adds everyone first,** in Settings, Users, with the same email as their company account. Someone who isn't added can't come in. Roles are given in the wiki, not at the company.
- **The first time, the email decides who someone is.** From then on it is the id of their company account, so changing an email breaks nothing, and a new colleague who gets an old email doesn't get the old account.
- **The password in the wiki is deleted** when someone signs in with their company account, so it can't be used after they leave. An Admin keeps theirs, for a day when the company login doesn't work.
- **After 12 hours, people sign in again.** Usually that is one click. So someone whose company account is closed can still use the wiki for up to 12 hours. To stop it at once, disable them in Settings, Users.
- **People without a company account** keep using their email and password.
- **Signing out** only signs out of the wiki, not of the company account.

## When something is wrong

| What you see | What to do |
| --- | --- |
| The company login says the redirect address is wrong | It isn't exactly your address with `/signin-oidc` after it (step 2) |
| "Signing in with your company account didn't work" | The log says why. Often the secret is wrong or expired, or the server can't reach the service |
| "... can't open this wiki" | Add the person in Settings, Users, with exactly this email. When they are there already, they are disabled, or connected to another company account: see the next line |
| Someone got a new company account | In Settings, Users, open the person and choose "Disconnect company account". The next time, the email decides again |
| "... has no email that this wiki can trust" | Their account has no email, the service says it isn't confirmed, or it is a Microsoft guest or a private Google account |
| Nobody can sign in | An Admin signs in with their password. If they don't have one, `reset-password` on the server gives a temporary one, as in the guide of your install |

To turn it off, take the lines out and restart. Then people need a password again: in Settings, Users, each of them can get a temporary one.
