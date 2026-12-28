# The VPN doesn't connect
Author: Ana Reyes
Tags: vpn, network, common

First check that you have internet: open any website. No website either? Then it isn't the VPN.

## Look for your message

| Message | Why | What to do |
| --- | --- | --- |
| Wrong name or password | Your password has changed | Sign in with the new one. See [reset a password](/guide/it-support-example/accounts/reset-a-forgotten-password) |
| The server doesn't answer | The Wi-Fi of a hotel or café blocks it | Use the hotspot of your phone |
| Certificate has expired | Your laptop hasn't been in the office for a while | Bring it to IT. It takes 5 minutes |

## Connected, but nothing opens

Close the VPN, then clear the addresses that Windows remembers:

```
ipconfig /flushdns
```

Connect again. This fixes it when only websites of the company don't open.

> [!TIP]
> Working from a new place tomorrow? Try the VPN today, while IT is still there to help.
