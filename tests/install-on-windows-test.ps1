# Installs WikiNatin on this computer with the commands of docs/install-on-windows.md itself, so the guide can't go out of
# date. ONLY FOR A COMPUTER TO THROW AWAY, such as in CI: it installs services and doesn't clean up. .NET 10 and Postgres
# are already there. PGPASSWORD is the password of the Postgres user "postgres".
#   tests/install-on-windows-test.ps1          as a service
#   tests/install-on-windows-test.ps1 -iis     in IIS
param([switch] $iis)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This changes the computer it runs on. It is only for CI.' }

$repo = Split-Path $PSScriptRoot
$packages = Join-Path $env:TEMP 'wikinatin-package'
$wiki = 'http://localhost:8090'
$data = 'C:\ProgramData\WikiNatin'
$cookies = Join-Path $env:TEMP 'wikinatin-cookies.txt'
$account = if ($iis) { 'IIS APPPOOL\WikiNatin' } else { 'NT SERVICE\WikiNatin' }
$guide = Get-Content (Join-Path $repo 'docs\install-on-windows.md') -Encoding UTF8

function Step([string] $text) { Write-Host "== $text" }

# Stops at a program that fails, which PowerShell doesn't do by itself.
function Assert-Worked([string] $what) { if ($LASTEXITCODE -ne 0) { throw "FAILED: $what" } }
function Assert([bool] $isTrue, [string] $what) { if (-not $isTrue) { throw "FAILED: $what" } }

# The blocks with commands in one step of the guide, without those for the other way to run it. They download the package that was made here, not the last release.
function Get-Commands([int] $number) {
    $inStep = $false
    $block = $null
    foreach ($line in $guide) {
        if ($line.StartsWith('## ')) { $inStep = $line.StartsWith("## $number. ") }
        if ($line.StartsWith('#')) { $isOther = $line -eq $(if ($iis) { '### As a service' } else { '### In IIS' }) }
        elseif ($inStep -and -not $isOther -and $line -eq '```powershell') { $block = @() }
        elseif ($line -eq '```' -and $null -ne $block) { , $block; $block = $null }
        elseif ($null -ne $block) { $block += $line -replace 'https://github\.com/\S*/', "file:///$($packages.Replace('\', '/'))/" -replace 'wikinatin upgrade$', "wikinatin upgrade $packages\wikinatin-windows.zip" }
    }
}
function Invoke-Commands([string[]] $commands) {
    foreach ($command in $commands) {
        Write-Host "PS> $command"
        $global:LASTEXITCODE = 0
        Invoke-Expression $command | Out-Host
        Assert-Worked $command
    }
}

function Wait-Wiki([string] $address, [string] $what) {
    foreach ($try in 1..60) {
        if ((& curl.exe -sk "$address/health") -eq 'Healthy') { $global:LASTEXITCODE = 0; return }
        Start-Sleep 1
    }
    & curl.exe -ski "$address/health" | Select-Object -First 30 | Out-Host
    if ($iis) { Get-ChildItem IIS:\AppPools, IIS:\Sites | Format-Table Name, State -AutoSize | Out-Host }
    Get-WinEvent -FilterHashtable @{ LogName = 'Application', 'System'; Level = 1, 2, 3; StartTime = (Get-Date).AddMinutes(-15) } -MaxEvents 40 -ErrorAction SilentlyContinue |
        Where-Object ProviderName -NotLike '*Security-SPP' | Select-Object -First 10 | Format-List TimeCreated, ProviderName, Message | Out-Host
    throw "FAILED: $what"
}
function Open-Page([string] $address) {
    (& curl.exe -sSk --fail -L -b $cookies -c $cookies $address) -join "`n"
    Assert-Worked "opening $address"
}
function Get-Token([string] $address) {
    if ((Open-Page $address) -notmatch '__RequestVerificationToken"[^>]* value="([^"]*)') { throw "FAILED: no form on $address" }
    $Matches[1]
}

# As the user of the wiki, with the password from its settings.
$bin = (Get-ChildItem 'C:\Program Files\PostgreSQL\*\bin\psql.exe' | Select-Object -Last 1).DirectoryName
function Invoke-Sql([string] $sql) {
    $before = $env:PGPASSWORD
    $env:PGPASSWORD = [regex]::Match((Get-Content "$data\wikinatin.ini" -Raw), 'Password=([0-9a-f]+)').Groups[1].Value
    try { & "$bin\psql.exe" -X -qAt -w -h localhost -U wikinatin -d wikinatin -v ON_ERROR_STOP=1 -c $sql } finally { $env:PGPASSWORD = $before }
    Assert-Worked $sql
}

Step 'Make the package'
New-Item $packages -ItemType Directory -Force | Out-Null
& (Join-Path $repo 'windows\package.ps1') $packages | Select-Object -Last 1

if ($iis) {
    Step 'Turn on IIS by the guide'
    foreach ($block in Get-Commands 2) { Invoke-Commands $block }
    $bundle = Join-Path $env:TEMP 'hosting-bundle.exe'
    & curl.exe -sSfLo $bundle 'https://aka.ms/dotnet/10.0/dotnet-hosting-win.exe'
    Assert-Worked 'downloading the Hosting Bundle'
    $setup = Start-Process $bundle '/install', '/quiet', '/norestart' -Wait -PassThru
    Assert ($setup.ExitCode -in 0, 3010) "installing the Hosting Bundle ($($setup.ExitCode))"
    # Another site of the company, which has to keep working.
    Import-Module WebAdministration
    Set-Content 'C:\inetpub\wwwroot\other.txt' 'The other site'
    Start-Service W3SVC
    if ((Get-WebsiteState 'Default Web Site').Value -ne 'Started') { Start-Website 'Default Web Site' }
}
function Assert-OtherSite { Assert (-not $iis -or ((& curl.exe -s http://127.0.0.1/other.txt) -eq 'The other site')) 'the other site in IIS is away' }

Step 'Install by the guide'
# As if another user made the folder first, to keep rights to it.
New-Item $data -ItemType Directory | Out-Null
& icacls.exe $data /grant '*S-1-5-32-545:(OI)(CI)F' | Out-Null
# It asks how people sign in. Nobody can type here, so this gives the answer with the command, and tries the question below.
foreach ($block in Get-Commands 3) { Invoke-Commands ($block -replace '^(\.\\wikinatin install iis)$', '$1 password') }
& {
    Assert ((Get-Content '.\wikinatin.ps1' -Raw) -match '(?ms)^function Read-SignIn \{.*?^\}') 'the question is gone'
    Invoke-Expression $Matches[0]
    $typed = New-Object Collections.Queue
    function Read-Host { $typed.Dequeue() }
    foreach ($answer in 'x', '1', '', '2') { $typed.Enqueue($answer) }
    Assert ((Read-SignIn) -eq 'password' -and (Read-SignIn) -eq 'windows') 'the question gives another answer'
}
Assert-OtherSite
$env:PGPASSWORD = '' # From here on, it needs only its own settings.
Wait-Wiki $wiki 'it does not start'
$token = Get-Token "$wiki/setup"
& curl.exe -sS --fail -L -b $cookies -c $cookies -o NUL "$wiki/setup" --form-string "__RequestVerificationToken=$token" `
    --form-string 'Form.Name=Ana' --form-string 'Form.Email=ana@example.com' `
    --form-string 'Form.Password=Correct-horse-9-battery' --form-string 'Form.RepeatPassword=Correct-horse-9-battery'
Assert-Worked 'sending the setup'
Assert ((Invoke-Sql 'SELECT count(*) FROM users') -eq '1') 'creating the Admin'

Step 'Upload a file'
$token = Get-Token "$wiki/spaces/new"
& curl.exe -sS --fail -L -b $cookies -c $cookies -o NUL "$wiki/spaces/new" --form-string "__RequestVerificationToken=$token" --form-string 'Form.Name=Network'
Assert-Worked 'creating a space'
$plan = Join-Path $env:TEMP 'plan.txt'
[IO.File]::WriteAllText($plan, 'The plan')
$token = Get-Token "$wiki/pages/new/1"
& curl.exe -sS --fail -L -b $cookies -c $cookies -o NUL "$wiki/files/add?space=1" --form-string "__RequestVerificationToken=$token" -F "Upload=@$plan"
Assert-Worked 'uploading'
$token = Get-Token "$wiki/pages/new/1"
& curl.exe -sS --fail -L -b $cookies -c $cookies -o NUL "$wiki/pages/new/1" --form-string "__RequestVerificationToken=$token" `
    --form-string 'Form.Title=Router' --form-string 'Form.Html=<p>Restart it with care</p>' --form-string 'NewFileIds=1'
Assert-Worked 'saving a page'
Assert ((Open-Page "$wiki/files/1") -eq 'The plan') 'the file was not saved'

Step 'Give it only the rights it needs'
if ($iis) {
    $owners = Get-CimInstance Win32_Process -Filter "Name='w3wp.exe'" | Where-Object CommandLine -Like '*"WikiNatin"*' | Invoke-CimMethod -MethodName GetOwner
    Assert (@($owners).Count -eq 1 -and $owners.User -eq 'WikiNatin' -and $owners.Domain -eq 'IIS APPPOOL') "it doesn't run once, as its own user"
}
else { Assert ((Get-CimInstance Win32_Service -Filter "Name='WikiNatin'").StartName -eq $account) "it doesn't run as its own user" }
# IIS listens for everyone, and then refuses who comes in through another address.
$address = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object IPAddress -NE '127.0.0.1' | Select-Object -First 1).IPAddress
$answer = (& curl.exe -s -m 10 -H 'Host: localhost:8090' "http://${address}:8090/health") -join "`n"
Assert ($answer -ne 'Healthy') 'it is open to other computers'
foreach ($path in $data, "$data\wikinatin.ini", "$data\files", "$data\backups") {
    $others = (Get-Acl $path).Access.IdentityReference.Value | Where-Object { $_ -notin 'NT AUTHORITY\SYSTEM', 'BUILTIN\Administrators', $account }
    Assert (-not $others) "$path is open to $others"
}
Assert ($account -notin (Get-Acl "$data\backups").Access.IdentityReference.Value) 'the service can read the backups'

foreach ($path in 'C:\Program Files\WikiNatin\WikiNatin.Web.exe', 'C:\Program Files\WikiNatin\web.config', 'C:\Program Files\WikiNatin\windows\wikinatin.ps1') {
    $writers = (Get-Acl $path).Access | Where-Object { "$($_.FileSystemRights)" -match 'Write|Modify|FullControl' } | ForEach-Object { $_.IdentityReference.Value }
    Assert (-not ($writers | Where-Object { $_ -notin 'NT AUTHORITY\SYSTEM', 'BUILTIN\Administrators', 'NT SERVICE\TrustedInstaller' })) "others can change $path"
}

Step 'Search in every language'
Assert ((Invoke-Sql "SELECT show_trgm(chr(241) || chr(241)) <> '{}'") -eq 't') 'words with other letters than a to z are not compared'

Step 'Answer like everywhere else'
$token = Get-Token "$wiki/spaces/new"
& curl.exe -sS --fail -L -b $cookies -c $cookies -o NUL "$wiki/spaces/new" --form-string "__RequestVerificationToken=$token" --form-string 'Form.Name=Bin'
Assert-Worked 'creating a space named Bin'
Assert ((Open-Page "$wiki/spaces/2/bin") -match '>Bin</h1>') 'IIS hides a page with a name of its own'
$missing = (& curl.exe -sS -i -b $cookies "$wiki/pages/999") -join "`n"
Assert ($missing -match '^HTTP/1.1 404' -and $missing -match 'stylesheet') 'a missing page does not show our own page'
Assert ($missing -notmatch '(?m)^(Server|X-Powered-By):') 'it says which server it is'
# More than the 30 MB that a server allows by itself. The app's own limit is 100 MB.
$big = Join-Path $env:TEMP 'big.txt'
[IO.File]::WriteAllBytes($big, (New-Object byte[] (40MB)))
$token = Get-Token "$wiki/pages/new/1"
$status = & curl.exe -sS -b $cookies -c $cookies -o NUL -w '%{http_code}' "$wiki/files/add?space=1" --form-string "__RequestVerificationToken=$token" -F "Upload=@$big"
Assert ($status -notin '413', '404', '500', '000') "a file of 40 MB gets $status from the server"

Step 'Back up and restore'
foreach ($block in Get-Commands 7) { Invoke-Commands $block }
$backup = (Get-ChildItem "$data\backups\wikinatin-*.tar").Name
Assert (@($backup).Count -eq 1) 'there is not one backup'
Start-Sleep 2 # A backup is named after the second, and never replaces another one.
Start-ScheduledTask 'WikiNatin backup'
# Windows can take a moment to begin. Until it is done, the result is one of these: "has not run yet" or "is running".
foreach ($try in 1..60) {
    Start-Sleep 1
    $result = (Get-ScheduledTaskInfo 'WikiNatin backup').LastTaskResult
    if ($result -notin 267011, 267009) { break }
}
Assert ($result -eq 0) "the daily backup fails with $result"
Assert (@(Get-ChildItem "$data\backups\wikinatin-*.tar").Count -eq 2) 'the daily backup made nothing'
Invoke-Sql "UPDATE users SET name = 'Someone else'"
.\wikinatin restore $backup --replace
Assert ($LASTEXITCODE -ne 0) 'it restored while the wiki was running'
Invoke-Commands '.\wikinatin stop'
Get-ChildItem "$data\files" | Remove-Item -Recurse
.\wikinatin restore $backup
Assert ($LASTEXITCODE -ne 0) 'it replaced a wiki without --replace'
.\wikinatin restore $backup --replace
Assert-Worked 'restoring'
Invoke-Commands '.\wikinatin start'
Wait-Wiki $wiki 'the restored wiki does not start'
Assert ((Invoke-Sql 'SELECT name FROM users') -eq 'Ana') 'the restored wiki is different'
Assert ((Open-Page "$wiki/files/1") -eq 'The plan') 'the restored file is missing'
Add-Content "$data\wikinatin.ini" 'BackupFolder=C:\missing'
.\wikinatin backup
Assert ($LASTEXITCODE -ne 0) 'it backs up to a folder that is missing'
(Get-Content "$data\wikinatin.ini") -ne 'BackupFolder=C:\missing' | Set-Content "$data\wikinatin.ini"

Step 'Upgrade by the guide'
.\wikinatin upgrade $plan
Assert ($LASTEXITCODE -ne 0) 'it upgrades to a file that is something else'
Wait-Wiki $wiki 'a wrong file stopped the wiki'
$old = 'C:\Program Files\WikiNatin\from-the-old-version.txt'
Set-Content $old 'old'
$before = @(Get-ChildItem "$data\backups\wikinatin-*.tar").Count
Invoke-Commands (Get-Commands 8)
Assert (-not (Test-Path $old) -and -not (Get-ChildItem $data -Filter '.upgrade-*')) 'the upgrade leaves old files'
Assert (@(Get-ChildItem "$data\backups\wikinatin-*.tar").Count -gt $before) 'the upgrade makes no backup'
Wait-Wiki $wiki 'it does not start after the upgrade'
Assert ((Open-Page $wiki) -match 'Ana') 'the upgrade signed the user out'

Step 'Sign in with Windows'
if ($iis) {
    Assert ((& curl.exe -s -o NUL -w '%{http_code}' "$wiki/signin/windows") -eq '404') 'it is on without choosing it'
    Invoke-Commands '.\wikinatin sign-in windows'
    Wait-Wiki $wiki 'it does not start with Windows accounts'
    Assert ((Open-Page "$wiki/health") -eq 'Healthy') 'the wiki now asks everyone for a Windows account'
    # Two real accounts of this computer. In a company they come from the Active Directory.
    foreach ($name in 'wikiben', 'wikieve') {
        New-LocalUser $name -Password (ConvertTo-SecureString 'Correct-horse-9-battery' -AsPlainText -Force) | Out-Null
    }
    $asked = (& curl.exe -s -i "$wiki/signin/windows") -join "`n"
    Assert ($asked -match '^HTTP/1.1 401' -and $asked -match '(?m)^WWW-Authenticate: Negotiate' -and $asked -match 'use a password') 'it does not ask who someone is'

    # The wiki finds the real account by its name.
    foreach ($try in @{ Account = 'nobody-at-all'; Works = $false }, @{ Account = 'WIKIBEN'; Works = $true }) {
        $token = Get-Token "$wiki/users/new"
        $page = (& curl.exe -sS -b $cookies -c $cookies "$wiki/users/new" --form-string "__RequestVerificationToken=$token" `
            --form-string 'Form.Name=Ben' --form-string 'Form.Email=ben@example.com' --form-string "Form.WindowsAccount=$($try.Account)") -join "`n"
        Assert (($page -match 'Temporary password') -eq $try.Works) "adding a user with the Windows account $($try.Account)"
    }
    Assert ((Invoke-Sql "SELECT provider_display_name || ' ' || (provider_key LIKE 'S-1-5-21-%') FROM user_logins") -eq "$env:COMPUTERNAME\wikiben true") 'the account is not kept by its id'

    function Open-WithWindows([string] $name, [string] $address) {
        $jar = Join-Path $env:TEMP "wikinatin-$name.txt"
        (& curl.exe -sS -L --negotiate -u "${name}:Correct-horse-9-battery" -b $jar -c $jar "$wiki$address") -join "`n"
        Assert-Worked "opening $address as $name"
    }
    Assert ((Open-WithWindows 'wikiben' '/account') -match 'type="password"') 'a Windows account counts as signed in without the wiki'
    Assert ((Open-WithWindows 'wikiben' '/signin/windows?returnUrl=/account') -match 'ben@example\.com') 'signing in with Windows'
    Assert ((Open-WithWindows 'wikieve' '/signin/windows') -match 'wikieve can') 'someone no Admin added is not refused'
    Assert ((Open-WithWindows 'wikieve' '/account') -match 'type="password"') 'someone no Admin added comes in'

    Invoke-Commands '.\wikinatin sign-in password'
    Wait-Wiki $wiki 'it does not start with passwords again'
    Assert ((& curl.exe -s -o NUL -w '%{http_code}' "$wiki/signin/windows") -eq '404') 'signing in with Windows is still on'
    Invoke-Commands '.\wikinatin sign-in windows'
    Wait-Wiki $wiki 'it does not start with Windows accounts again'
    Assert (@((Get-Content "$data\wikinatin.ini") -match 'WindowsLogin=').Count -eq 1) 'the setting is there more than once'
    Assert-OtherSite
}
else {
    .\wikinatin sign-in windows
    Assert ($LASTEXITCODE -ne 0) 'a service can sign in with Windows'
}

Step 'Reset a password'
$answer = & 'C:\Program Files\WikiNatin\windows\wikinatin.cmd' reset-password ana@example.com
Assert ("$answer" -match 'Temporary password') 'resetting a password'

Step 'HTTPS by the guide'
$blocks = Get-Commands 5
Add-Content "$data\wikinatin.ini" 'PublicAddress=https://localhost'
if ($iis) {
    $certificate = New-SelfSignedCertificate -DnsName localhost -CertStoreLocation Cert:\LocalMachine\My
    Invoke-Commands $blocks[0]
    Invoke-Commands ($blocks[1] -replace 'wiki\.example\.com', 'localhost' -replace 'THUMBPRINT', $certificate.Thumbprint)
}
else {
    Invoke-Commands $blocks[0]
    # IIS of this image has port 80.
    if (Get-Service W3SVC -ErrorAction SilentlyContinue) { Stop-Service W3SVC -Force }
    [IO.File]::WriteAllText('C:\Program Files\Caddy\Caddyfile', "{`n`tstorage file_system C:/ProgramData/Caddy`n}`n`nlocalhost {`n`ttls internal`n`treverse_proxy 127.0.0.1:8090`n}`n")
    Invoke-Commands $blocks[1]
}
Wait-Wiki 'https://localhost' 'HTTPS does not answer'
Assert ($iis -or (Test-Path 'C:\ProgramData\Caddy\pki\authorities\local\root.crt')) 'the root certificate is somewhere else'
Assert ((Open-Page 'https://localhost/') -match 'type="password"') 'the sign-in page over HTTPS'
if ($iis) {
    Assert ((& curl.exe -s -o NUL -w '%{redirect_url}' 'http://localhost/pages/1?a=b') -eq 'https://localhost/pages/1?a=b') 'http does not go on to https'
    # Nobody can choose who they are, to keep trying passwords.
    $tries = Join-Path $env:TEMP 'wikinatin-tries.txt'
    foreach ($try in 1..21) {
        $token = [regex]::Match(((& curl.exe -sSk -b $tries -c $tries https://localhost/signin) -join "`n"), '__RequestVerificationToken"[^>]* value="([^"]*)').Groups[1].Value
        $status = & curl.exe -sSk -b $tries -c $tries -o NUL -w '%{http_code}' https://localhost/signin -H "X-Forwarded-For: 203.0.113.$try" `
            --form-string "__RequestVerificationToken=$token" --form-string 'Form.Email=nobody@example.com' --form-string 'Form.Password=wrong'
    }
    Assert ($status -eq '429') "with a made-up address, try 21 gets $status"
    & curl.exe -sk -o NUL 'https://localhost/reset-password?user=1&code=NotForTheLog'
    & netsh.exe http flush logbuffer | Out-Null
    $id = (Get-Website WikiNatin).id
    $log = Get-Content "C:\inetpub\logs\LogFiles\W3SVC$id\*.log"
    Assert (($log -match '/reset-password').Count -gt 0) 'IIS keeps no log'
    Assert (-not ($log -match 'NotForTheLog')) 'IIS logs the code to choose a new password'
    Assert-OtherSite
}

Step 'Start again by itself'
if ($iis) {
    # Not by asking it something, because that also starts it. Its connection to the database shows that it runs.
    $connections = "SELECT count(*) FROM pg_stat_activity WHERE usename = 'wikinatin' AND pid <> pg_backend_pid()"
    function Stop-Worker { Get-CimInstance Win32_Process -Filter "Name='w3wp.exe'" | Where-Object CommandLine -Like '*"WikiNatin"*' | ForEach-Object { Stop-Process $_.ProcessId -Force } }
    $restarts = @{ 'a crash' = { Stop-Worker }; 'a restart of IIS' = { Restart-Service W3SVC -Force } }
    foreach ($name in $restarts.Keys) {
        & $restarts[$name]
        Start-Sleep 5
        foreach ($try in 1..60) { if ((Invoke-Sql $connections) -ne '0') { break }; Start-Sleep 1 }
        Assert ((Invoke-Sql $connections) -ne '0') "it does not start by itself after $name"
        Wait-Wiki 'https://localhost' "it does not answer after $name"
    }
    $pool = Get-Item IIS:\AppPools\WikiNatin
    Assert ($pool.autoStart -and $pool.startMode -eq 'AlwaysRunning' -and $pool.processModel.idleTimeout -eq 0) 'the pool can sleep'
    Assert ($pool.recycling.disallowOverlappingRotation -and $pool.recycling.periodicRestart.time -eq 0) 'the pool can run two copies'
}
else {
    Assert ((Get-Service WikiNatin).StartType -eq 'Automatic') 'it does not start after a reboot'
    Stop-Process -Name WikiNatin.Web -Force
    Wait-Wiki $wiki 'it does not start again after it stopped'
}

$global:LASTEXITCODE = 0
Write-Host 'Everything works.'
