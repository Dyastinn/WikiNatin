# Sign in with a Windows account

Optional, and only for a wiki [in IIS](install-on-windows.md). People sign in with the account of their computer at work, from the Active Directory (AD) of your company. On a computer of the company, they type no password. The wiki never sees the password: IIS asks Windows who someone is.

Does your company use Microsoft 365 or Google for its accounts? Then [company-login.md](company-login.md) also works on phones and at home. You can't use both at the same time.

We tested it on Windows Server with accounts of the server itself, not yet inside a real domain. So [try it](#4-try-it) before you tell your team.

## 1. What you need

- The server is in the domain of your company. `(Get-CimInstance Win32_ComputerSystem).Domain` shows which one.
- IIS answers people itself. It doesn't work behind another proxy or load balancer.
- HTTPS, as in step 5 of the [guide](install-on-windows.md#5-https).

## 2. Turn it on

The installer asks for it. For a wiki that is already there, in `C:\Program Files\WikiNatin\windows`:

```powershell
Install-WindowsFeature Web-Windows-Auth
.\wikinatin sign-in windows
```

This changes only the site of the wiki. `.\wikinatin sign-in password` turns it off again.

## 3. Let browsers do it by themselves

Edge and Chrome only send a Windows account to sites of your own network. They know a name without dots, such as `https://wiki`. With a name such as `wiki.example.com`, they ask for the Windows password, until someone who manages the computers adds it: in Group Policy, "Site to Zone Assignment List", with `https://wiki.example.com` as the name and `1` as the value.

When the name of the wiki isn't the name of the server, someone who manages the domain also runs this once, with your own name and the name of the server:

```
setspn -S HTTP/wiki.example.com SERVERNAME
```

Without it, Windows uses an older and weaker way (NTLM), which some companies turned off.

## 4. Try it

1. As Admin, open yourself in Settings, Users. Fill in your Windows account, such as `COMPANY\ana`, and save. `whoami` on your computer shows it.
2. Sign out, and choose "Sign in with your Windows account".

You keep your password as Admin, so you can always come back in.

## 5. How it works for people

- **An Admin adds everyone first,** in Settings, Users, with their Windows account. Someone who isn't added can't come in, although the company knows them. Roles are given in the wiki.
- **The first time, people press the button.** After that, the wiki opens by itself in that browser, until they sign out.
- **The password in the wiki is deleted** when someone signs in with Windows, so it can't be used after they leave. An Admin keeps theirs.
- **After 12 hours, Windows is asked again.** Someone whose account is closed can use the wiki for up to 12 hours. To stop it at once, disable them in Settings, Users.
- **The wiki remembers the account, not its name.** When a new colleague gets the account name of someone who left, they don't get their user.
- **On a phone or a computer outside the company,** the browser asks for a Windows name and password, and that doesn't work everywhere. Someone without a Windows account in the wiki uses an email and password.

## When something is wrong

| What you see | What to do |
| --- | --- |
| "Windows doesn't know this account" | Write it as `whoami` shows it. The server has to be in the domain |
| "... can't open this wiki" | Add this account to the user in Settings, Users. When it is there already, the user is disabled |
| The browser asks for a name and password at work | See step 3 |
| It keeps asking, also with the right password | Often the name of the server: run the `setspn` line of step 3. On the server itself, use `http://localhost:8090` or another computer |
| "Signing in with Windows doesn't work now" | IIS doesn't ask for it: run `.\wikinatin sign-in windows` again |
| Nobody can sign in | An Admin signs in with their password, or `.\wikinatin reset-password` gives a new one |

After `.\wikinatin sign-in password`, people need a password again: in Settings, Users, each of them can get a temporary one.
