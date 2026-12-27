# Installs WikiNatin on this computer with the commands of docs/install-on-windows.md itself, so the guide can't go out of
# date. ONLY FOR A COMPUTER TO THROW AWAY, such as in CI: it installs services and doesn't clean up. .NET 10 and Postgres
# are already there. PGPASSWORD is the password of the Postgres user "postgres".
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This changes the computer it runs on. It is only for CI.' }

$repo = Split-Path $PSScriptRoot
$packages = Join-Path $env:TEMP 'wikinatin-package'
$wiki = 'http://localhost:8090'
$data = 'C:\ProgramData\WikiNatin'
$cookies = Join-Path $env:TEMP 'wikinatin-cookies.txt'
$guide = Get-Content (Join-Path $repo 'docs\install-on-windows.md') -Encoding UTF8

function Step([string] $text) { Write-Host "== $text" }

# Stops at a program that fails, which PowerShell doesn't do by itself.
function Assert-Worked([string] $what) { if ($LASTEXITCODE -ne 0) { throw "FAILED: $what" } }
function Assert([bool] $isTrue, [string] $what) { if (-not $isTrue) { throw "FAILED: $what" } }

# The blocks with commands in one step of the guide. They download the package that was made here, not the last release.
function Get-Commands([int] $number) {
    $inStep = $false
    $block = $null
    foreach ($line in $guide) {
        if ($line.StartsWith('## ')) { $inStep = $line.StartsWith("## $number. ") }
        elseif ($inStep -and $line -eq '```powershell') { $block = @() }
        elseif ($line -eq '```' -and $null -ne $block) { , $block; $block = $null }
        elseif ($null -ne $block) { $block += $line -replace 'https://github\.com/\S*/', "file:///$($packages.Replace('\', '/'))/" }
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
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 1, 2 } -MaxEvents 10 -ErrorAction SilentlyContinue | Format-List TimeCreated, ProviderName, Message | Out-Host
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

Step 'Install by the guide'
# As if another user made the folder first, to keep rights to it.
New-Item $data -ItemType Directory | Out-Null
& icacls.exe $data /grant '*S-1-5-32-545:(OI)(CI)F' | Out-Null
Invoke-Commands (Get-Commands 3)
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
Assert ((Get-CimInstance Win32_Service -Filter "Name='WikiNatin'").StartName -eq 'NT SERVICE\WikiNatin') "it doesn't run as its own user"
Assert (-not (Get-NetTCPConnection -LocalPort 8090 -State Listen | Where-Object LocalAddress -NE '127.0.0.1')) 'it is open to other computers'
foreach ($path in $data, "$data\wikinatin.ini", "$data\files", "$data\backups") {
    $others = (Get-Acl $path).Access.IdentityReference.Value | Where-Object { $_ -notin 'NT AUTHORITY\SYSTEM', 'BUILTIN\Administrators', 'NT SERVICE\WikiNatin' }
    Assert (-not $others) "$path is open to $others"
}
Assert ('NT SERVICE\WikiNatin' -notin (Get-Acl "$data\backups").Access.IdentityReference.Value) 'the service can read the backups'

foreach ($path in 'C:\Program Files\WikiNatin\WikiNatin.Web.exe', 'C:\Program Files\WikiNatin\windows\wikinatin.ps1') {
    $writers = (Get-Acl $path).Access | Where-Object { "$($_.FileSystemRights)" -match 'Write|Modify|FullControl' } | ForEach-Object { $_.IdentityReference.Value }
    Assert (-not ($writers | Where-Object { $_ -notin 'NT AUTHORITY\SYSTEM', 'BUILTIN\Administrators', 'NT SERVICE\TrustedInstaller' })) "others can change $path"
}

Step 'Search in every language'
Assert ((Invoke-Sql "SELECT show_trgm(chr(241) || chr(241)) <> '{}'") -eq 't') 'words with other letters than a to z are not compared'

Step 'Back up and restore'
foreach ($block in Get-Commands 7) { Invoke-Commands $block }
$backup = (Get-ChildItem "$data\backups\wikinatin-*.tar").Name
Assert (@($backup).Count -eq 1) 'there is not one backup'
Start-ScheduledTask 'WikiNatin backup'
foreach ($try in 1..60) { Start-Sleep 1; if ((Get-ScheduledTask 'WikiNatin backup').State -eq 'Ready') { break } }
Assert ((Get-ScheduledTaskInfo 'WikiNatin backup').LastTaskResult -eq 0) 'the daily backup fails'
Assert (@(Get-ChildItem "$data\backups\wikinatin-*.tar").Count -eq 2) 'the daily backup made nothing'
Invoke-Sql "UPDATE users SET name = 'Someone else'"
.\wikinatin restore $backup --replace
Assert ($LASTEXITCODE -ne 0) 'it restored while the wiki was running'
Stop-Service WikiNatin
Get-ChildItem "$data\files" | Remove-Item -Recurse
.\wikinatin restore $backup
Assert ($LASTEXITCODE -ne 0) 'it replaced a wiki without --replace'
.\wikinatin restore $backup --replace
Assert-Worked 'restoring'
Start-Service WikiNatin
Wait-Wiki $wiki 'the restored wiki does not start'
Assert ((Invoke-Sql 'SELECT name FROM users') -eq 'Ana') 'the restored wiki is different'
Assert ((Open-Page "$wiki/files/1") -eq 'The plan') 'the restored file is missing'
Add-Content "$data\wikinatin.ini" 'BackupFolder=C:\missing'
.\wikinatin backup
Assert ($LASTEXITCODE -ne 0) 'it backs up to a folder that is missing'
(Get-Content "$data\wikinatin.ini") -ne 'BackupFolder=C:\missing' | Set-Content "$data\wikinatin.ini"

Step 'Upgrade by the guide'
Invoke-Commands (Get-Commands 8)
Wait-Wiki $wiki 'it does not start after the upgrade'
Assert ((Open-Page $wiki) -match 'Ana') 'the upgrade signed the user out'

Step 'Reset a password'
$answer = & 'C:\Program Files\WikiNatin\windows\wikinatin.cmd' reset-password ana@example.com
Assert ("$answer" -match 'Temporary password') 'resetting a password'

Step 'HTTPS by the guide'
$blocks = Get-Commands 5
Invoke-Commands $blocks[0]
# IIS of this image has port 80.
if (Get-Service W3SVC -ErrorAction SilentlyContinue) { Stop-Service W3SVC -Force }
[IO.File]::WriteAllText('C:\Program Files\Caddy\Caddyfile', "{`n`tstorage file_system C:/ProgramData/Caddy`n}`n`nlocalhost {`n`ttls internal`n`treverse_proxy 127.0.0.1:8090`n}`n")
Add-Content "$data\wikinatin.ini" 'PublicAddress=https://localhost'
Invoke-Commands $blocks[1]
Wait-Wiki 'https://localhost' 'HTTPS does not answer'
Assert ((Open-Page 'https://localhost/') -match 'type="password"') 'the sign-in page over HTTPS'
Assert (Test-Path 'C:\ProgramData\Caddy\pki\authorities\local\root.crt') 'the root certificate is somewhere else'

Step 'Start again by itself'
Assert ((Get-Service WikiNatin).StartType -eq 'Automatic') 'it does not start after a reboot'
Stop-Process -Name WikiNatin.Web -Force
Wait-Wiki $wiki 'it does not start again after it stopped'

$global:LASTEXITCODE = 0
Write-Host 'Everything works.'
