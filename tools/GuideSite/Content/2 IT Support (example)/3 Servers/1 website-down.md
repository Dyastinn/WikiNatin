# Runbook: the website is down
Author: Ben Cruz
Tags: runbook, server
Files: files/outage-notes.txt
Pinned: yes

For whoever is on call. Work from top to bottom, and stop when it works again.

> [!TIP]
> Write down the time of each step in **outage-notes.txt** under this page. Tomorrow nobody remembers.

## 1. Is it really down?

Open the website on your phone, with Wi-Fi off. If it works there, only our own network has a problem.

## 2. Look at the server

Sign in to `web01`, and see if the website runs:

```
systemctl status website
```

- **active (running):** go to step 4.
- **failed** or **inactive:** go on with step 3.

## 3. Start it again

```
sudo systemctl restart website
journalctl -u website --since "10 minutes ago"
```

Wait one minute, and open the website again. When it stops once more, the last lines say why.

## 4. Is the disk full?

```
df -h /
```

Above 95%? Old logs are the usual reason. This removes what is older than two weeks:

```
sudo journalctl --vacuum-time=14d
```

## 5. Call for help

After 30 minutes, call, also at night.

| What | Who | When |
| --- | --- | --- |
| Server | Ana Reyes | Always |
| Internet connection | The provider, number on the router | When step 1 also fails on a phone |
| Telling customers | The manager on duty | Down for more than one hour |
