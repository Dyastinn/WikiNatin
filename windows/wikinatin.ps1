# Commands for the person who runs the server, on Windows without Docker (docs/install-on-windows.md).
# Written for the PowerShell that every Windows has (5.1). Only ASCII, because that one reads other letters wrong.
$ErrorActionPreference = 'Stop'

$app = Split-Path $PSScriptRoot
$program = Join-Path $app 'WikiNatin.Web.exe'
$data = Join-Path $env:ProgramData 'WikiNatin'
$settings = Join-Path $data 'wikinatin.ini'
$service = 'WikiNatin'
$site = 'WikiNatin' # The name in IIS, of the site and of its application pool.
$task = 'WikiNatin backup'

$usage = @'
Use, as administrator:
  .\wikinatin install        as a Windows service
  .\wikinatin install iis    as a site in IIS. It asks how people sign in; to skip that, add password or windows
  .\wikinatin sign-in password|windows    change that later (in IIS)
  .\wikinatin start|stop|restart
  .\wikinatin upgrade [file]    to the newest version, or to the one in a file you downloaded
  .\wikinatin backup
  .\wikinatin daily-backup on|off
  .\wikinatin restore <file in the backups folder> [--replace]
  .\wikinatin reset-password <email>
  .\wikinatin test-email <email>
'@

# Runs a program and stops when it fails, which PowerShell doesn't do by itself.
function Invoke-Program([string] $path, [string[]] $arguments) {
    & $path @arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path $path -Leaf) failed ($LASTEXITCODE)." }
}

# The newest one, because it can also read the backups of older ones.
function Get-Postgres([string] $name) {
    $path = Get-ChildItem (Join-Path $env:ProgramFiles "PostgreSQL\*\bin\$name.exe") |
        Sort-Object { [double] $_.Directory.Parent.Name } | Select-Object -Last 1
    if (-not $path) { throw 'Postgres is not installed in Program Files\PostgreSQL. Install it first.' }
    $path.FullName
}

# Null when it is not set.
function Get-Setting([string] $name) {
    foreach ($line in Get-Content $settings -Encoding UTF8) {
        if ($line -match "^\s*$([regex]::Escape($name))\s*=(.*)$") { return $Matches[1].Trim().Trim('"') }
    }
}

# For the programs of Postgres. They read the password from here, so it is never in a command others can see.
function Use-Database {
    $parts = @{}
    foreach ($part in (Get-Setting 'ConnectionStrings:Database') -split ';') {
        $name, $value = $part -split '=', 2
        if ($value) { $parts[$name.Trim()] = $value.Trim() }
    }
    $env:PGHOST = $parts['Host']
    $env:PGPORT = $parts['Port']
    $env:PGUSER = $parts['Username']
    $env:PGPASSWORD = $parts['Password']
}

# Only for administrators and Windows itself, and with the last two also for the user that runs the wiki.
function Protect-Item([string] $path, [string] $account, [string] $right) {
    $inherit = if (Test-Path $path -PathType Container) { '(OI)(CI)' } else { '' }
    # The numbers are the same in every language: SYSTEM and Administrators.
    $arguments = @($path, '/inheritance:r', '/grant:r', "*S-1-5-18:${inherit}F", "*S-1-5-32-544:${inherit}F")
    if ($account) { $arguments += "${account}:${inherit}$right" }
    Invoke-Program 'icacls.exe' ($arguments + '/q') | Out-Null
}

function New-Password {
    $bytes = New-Object byte[] 24
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    $random.GetBytes($bytes)
    -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

# "like" is the same for a new and a restored database, so names keep their order.
function New-Database([string] $name) {
    Invoke-Program (Get-Postgres 'psql') @('-X', '-q', '-w', '-v', 'ON_ERROR_STOP=1', '-d', 'postgres', '-c',
        "CREATE DATABASE $name OWNER wikinatin TEMPLATE template0 ENCODING 'UTF8' LOCALE 'en-US' LOCALE_PROVIDER icu ICU_LOCALE 'en-US'")
}

# True when the wiki is a site in IIS, and false when it is a service.
function Test-Iis {
    if (Get-Service $service -ErrorAction SilentlyContinue) { return $false }
    if (-not (Get-Module WebAdministration -ListAvailable)) { return $false }
    Import-Module WebAdministration
    Test-Path "IIS:\AppPools\$site"
}

function Test-Running {
    if (Test-Iis) { (Get-WebAppPoolState $site).Value -ne 'Stopped' } else { (Get-Service $service).Status -ne 'Stopped' }
}

function Start-Wiki {
    if (Test-Iis) { if (-not (Test-Running)) { Start-WebAppPool $site } } else { Start-Service $service }
}

function Stop-Wiki {
    if (-not (Test-Iis)) { Stop-Service $service; return }
    if (Test-Running) { Stop-WebAppPool $site }
    # IIS doesn't wait for it by itself, and until then its files are in use.
    foreach ($try in 1..120) {
        if (-not (Test-Running)) { return }
        Start-Sleep 1
    }
    throw 'IIS did not stop the wiki in 2 minutes.'
}

function Install-Service {
    New-Service $service -BinaryPathName "`"$program`" --SettingsFile=`"$settings`"" -DisplayName 'WikiNatin' `
        -Description 'The wiki of your team.' -StartupType Automatic | Out-Null
    Invoke-Program 'sc.exe' @('config', $service, 'obj=', "NT SERVICE\$service") | Out-Null
    Invoke-Program 'sc.exe' @('failure', $service, 'reset=', '86400', 'actions=', 'restart/5000') | Out-Null
    # For its errors. The service itself may not add this.
    if (-not [Diagnostics.EventLog]::SourceExists('WikiNatin.Web')) { New-EventLog -LogName Application -Source 'WikiNatin.Web' }
}

function Assert-Iis {
    if (-not (Get-Module WebAdministration -ListAvailable) -or -not (Test-Path "$env:SystemRoot\System32\inetsrv\warmup.dll")) {
        throw 'IIS or its Application Initialization is not installed. See step 2 of docs/install-on-windows.md.'
    }
    if (-not (Test-Path "$env:ProgramFiles\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll")) {
        throw 'The ASP.NET Core 10 Hosting Bundle is not installed, or it was installed before IIS. Install it (again).'
    }
    Import-Module WebAdministration
    if (Test-Path "IIS:\Sites\$site") { throw "IIS already has a site named $site." }
}

# The settings that make IIS run the wiki all the time, because it also works when nobody has it open, and never twice.
function Install-Pool {
    $pool = "IIS:\AppPools\$site"
    New-WebAppPool $site | Out-Null
    Set-ItemProperty $pool managedRuntimeVersion ''
    Set-ItemProperty $pool startMode AlwaysRunning
    Set-ItemProperty $pool processModel.idleTimeout ([TimeSpan]::Zero)
    Set-ItemProperty $pool recycling.periodicRestart.time ([TimeSpan]::Zero)
    Set-ItemProperty $pool recycling.disallowOverlappingRotation $true
    Add-WebConfigurationProperty -PSPath 'MACHINE/WEBROOT/APPHOST' -Name '.' -Value @{ name = 'SettingsFile'; value = $settings } `
        -Filter "system.applicationHost/applicationPools/add[@name='$site']/environmentVariables"
    # Windows knows the user of a new pool only after a moment.
    foreach ($try in 1..30) {
        try { (New-Object Security.Principal.NTAccount "IIS AppPool\$site").Translate([Security.Principal.SecurityIdentifier]) | Out-Null; return }
        catch { Start-Sleep 1 }
    }
    throw 'IIS did not make the user of the application pool.'
}

function Install-Site {
    # Without an id, this fails on a server that has no site yet.
    $id = 1 + (Get-ChildItem IIS:\Sites | Measure-Object id -Maximum).Maximum
    New-Website $site -Id $id -PhysicalPath $app -ApplicationPool $site -IPAddress 127.0.0.1 -Port 8090 | Out-Null
    New-WebBinding $site -Protocol http -IPAddress '[::1]' -Port 8090 # Most programs try this one first for "localhost".
    Set-ItemProperty "IIS:\Sites\$site" applicationDefaults.preloadEnabled $true
    # Not what is after the ? of an address: words people search for, and the codes to choose a new password.
    Set-ItemProperty "IIS:\Sites\$site" logFile.logExtFileFlags `
        'Date,Time,ClientIP,ServerIP,ServerPort,Method,UriStem,HttpStatus,HttpSubStatus,Win32Status,TimeTaken,UserAgent'
}

# For the site of the wiki only. Someone without a Windows account can still open the sign-in page.
function Set-WindowsAuthentication([bool] $isOn) {
    $filter = 'system.webServer/security/authentication'
    $where = @{ PSPath = 'MACHINE/WEBROOT/APPHOST'; Location = $site; Name = 'enabled' }
    Set-WebConfigurationProperty @where -Filter "$filter/windowsAuthentication" -Value $isOn
    Set-WebConfigurationProperty @where -Filter "$filter/anonymousAuthentication" -Value $true
}

function Assert-WindowsAuthentication {
    if (-not (Test-Path "$env:SystemRoot\System32\inetsrv\authsspi.dll")) {
        throw 'IIS can not ask for Windows accounts yet. Run this first: Install-WindowsFeature Web-Windows-Auth'
    }
}

function Read-SignIn {
    Write-Host 'How do people sign in?'
    Write-Host '  1  With an email and a password of the wiki'
    Write-Host '  2  With their Windows account (Active Directory). This server has to be in the domain of the company'
    foreach ($try in 1..5) {
        switch (Read-Host 'Type 1 or 2') { '1' { return 'password' } '2' { return 'windows' } }
    }
    throw 'Nothing was installed.'
}

# Later, for a wiki that is already there.
function Set-SignIn([string] $value) {
    if ($value -notin 'password', 'windows') { throw 'Use: .\wikinatin sign-in password|windows' }
    if (-not (Test-Iis)) { throw 'Signing in with Windows only works when the wiki is installed in IIS.' }
    $isOn = $value -eq 'windows'
    if ($isOn) { Assert-WindowsAuthentication }
    if ($isOn -and (Get-Setting 'CompanyLogin:Authority')) { throw "Remove the lines with CompanyLogin from $settings first." }

    # The line of the setting, also when it is off (;) or missing.
    $lines = @(Get-Content $settings -Encoding UTF8 | Where-Object { $_ -notmatch '^\s*;?\s*WindowsLogin\s*=' })
    [IO.File]::WriteAllLines($settings, [string[]] ($lines + "WindowsLogin=$("$isOn".ToLower())"))
    Set-WindowsAuthentication $isOn
    Stop-Wiki
    Start-Wiki
    if ($isOn) { Write-Host 'People can sign in with Windows, once an Admin fills in their Windows account in Settings, Users.' }
    else { Write-Host 'People sign in with a password. Who has none gets one from an Admin in Settings, Users: Reset password.' }
}

function Install-Wiki([string] $kind, [string] $signIn) {
    if (($kind -and $kind -ne 'iis') -or ($signIn -and $signIn -notin 'password', 'windows')) { throw $usage }
    $usesIis = $kind -eq 'iis'
    if ((Get-Service $service -ErrorAction SilentlyContinue) -or (Test-Iis)) { throw 'WikiNatin is already installed. To upgrade: .\wikinatin upgrade' }
    if (-not ((& dotnet --list-runtimes) -match '^Microsoft\.AspNetCore\.App 10\.')) { throw 'The ASP.NET Core 10 Runtime is not installed. Install it first.' }
    if ($usesIis) {
        Assert-Iis
        if (-not $signIn) { $signIn = Read-SignIn }
        if ($signIn -eq 'windows') { Assert-WindowsAuthentication }
    }
    $psql = Get-Postgres 'psql'

    $env:PGHOST = 'localhost'
    $env:PGUSER = 'postgres'
    if (-not $env:PGPASSWORD) {
        $typed = Read-Host 'Password of the Postgres user "postgres", which you chose when you installed Postgres' -AsSecureString
        $env:PGPASSWORD = (New-Object Net.NetworkCredential('', $typed)).Password
    }

    # First Windows, then the database. The service or pool exists before the rights, because Windows makes its user with it.
    try {
        if ($usesIis) { Install-Pool } else { Install-Service }
        $account = if ($usesIis) { "IIS AppPool\$site" } else { "NT SERVICE\$service" }

        New-Item $data -ItemType Directory -Force | Out-Null
        # Every user of Windows can make this folder first, and would keep rights to it.
        Invoke-Program 'icacls.exe' @($data, '/setowner', '*S-1-5-32-544', '/t', '/q') | Out-Null
        Invoke-Program 'icacls.exe' @($data, '/reset', '/t', '/q') | Out-Null
        Protect-Item $data $account 'RX'
        New-Item (Join-Path $data 'files'), (Join-Path $data 'backups') -ItemType Directory -Force | Out-Null
        Protect-Item (Join-Path $data 'files') $account 'M'
        Protect-Item (Join-Path $data 'backups')

        $password = New-Password
        $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'wikinatin.ini'))
        $text = $text.Replace(';Password=', ";Password=$password").Replace('C:\ProgramData\WikiNatin', $data)
        if ($usesIis) { $text = $text.Replace('; BehindProxy=false', 'BehindProxy=false') }
        if ($signIn -eq 'windows') { $text = $text.Replace('; WindowsLogin=true', 'WindowsLogin=true') }
        [IO.File]::WriteAllText($settings, $text)

        # Through the input, so the password is not in a command others can see.
        # A user from an install that failed goes first. Postgres refuses that when it still has a wiki.
        $env:PGOPTIONS = '-c client_min_messages=warning'
        "DROP ROLE IF EXISTS wikinatin; CREATE ROLE wikinatin LOGIN CREATEDB PASSWORD '$password';" | & $psql -X -q -w -v ON_ERROR_STOP=1 -d postgres
        if ($LASTEXITCODE -ne 0) { throw 'Postgres did not make the user. The line above says why.' }
        New-Database 'wikinatin'
        if ($usesIis) {
            Install-Site
            Set-WindowsAuthentication ($signIn -eq 'windows')
        }
    }
    catch {
        if ($usesIis) { if (Test-Path "IIS:\AppPools\$site") { Remove-WebAppPool $site } } else { & sc.exe delete $service | Out-Null }
        throw
    }

    Start-Wiki
    Write-Host 'Installed. Now open http://localhost:8090 on this server and create the Admin.'
}

function Get-BackupFolder {
    $folder = Get-Setting 'BackupFolder'
    if (-not $folder) { $folder = Join-Path $data 'backups' }
    if (-not (Test-Path $folder -PathType Container)) { throw "The backup folder does not exist: $folder" }
    $folder
}

# The same file as docker/backup.sh makes, so a wiki can move between Windows, Linux and Docker.
function Backup-Wiki {
    $folder = Get-BackupFolder
    $files = Get-Setting 'Files:Folder'
    $work = Join-Path $folder ".unfinished-$([Guid]::NewGuid().ToString('N'))"
    New-Item $work -ItemType Directory | Out-Null
    try {
        Protect-Item $work
        Use-Database
        # The database first: a file is on disk before the database knows it, so every file it knows is there.
        Invoke-Program (Get-Postgres 'pg_dump') @('-w', '-d', 'wikinatin', '--format=custom', '-f', "$work\database.dump")
        Invoke-Program "$env:SystemRoot\System32\tar.exe" @('-cf', "$work\files.tar", '-C', $files, '.')
        $name = "wikinatin-$([DateTime]::UtcNow.ToString('yyyy-MM-dd-HHmmss')).tar"
        Invoke-Program "$env:SystemRoot\System32\tar.exe" @('-cf', "$work\$name", '-C', $work, 'database.dump', 'files.tar')
        Move-Item "$work\$name" "$folder\$name"
        Protect-Item "$folder\$name"
    }
    catch {
        [Console]::Error.WriteLine('The backup FAILED. Nothing was saved.')
        throw
    }
    finally {
        Remove-Item $work -Recurse -Force
    }

    $days = Get-Setting 'KeepDays'
    if (-not $days) { $days = 14 }
    Get-ChildItem $folder -File -Filter 'wikinatin-*.tar' |
        Where-Object { $_.Name -match '^wikinatin-\d{4}-\d\d-\d\d-\d{6}\.tar$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-[int] $days) } |
        Remove-Item
    Write-Host "Saved $folder\$name"
}

function Restore-Wiki([string] $name, [bool] $replaces) {
    $folder = Get-BackupFolder
    $backup = if ($name) { Join-Path $folder (Split-Path $name -Leaf) }
    if (-not $backup -or -not (Test-Path $backup -PathType Leaf)) {
        throw "The file has to be in $folder. These are there: $((Get-ChildItem $folder -File -Filter '*.tar').Name -join ', ')"
    }
    # It would keep working with the old database, and save files in between.
    if (Test-Running) { throw 'The wiki is running. Stop it first: .\wikinatin stop' }

    Use-Database
    $psql = Get-Postgres 'psql'
    $files = Get-Setting 'Files:Folder'
    $work = Join-Path $folder ".unfinished-$([Guid]::NewGuid().ToString('N'))"
    New-Item $work -ItemType Directory | Out-Null
    try {
        Protect-Item $work
        Invoke-Program "$env:SystemRoot\System32\tar.exe" @('-xf', $backup, '-C', $work, 'database.dump', 'files.tar')
        Invoke-Program "$env:SystemRoot\System32\tar.exe" @('-tf', "$work\files.tar") | Out-Null

        $hasTables = Invoke-Program $psql @('-X', '-qAt', '-w', '-d', 'wikinatin', '-c', "SELECT to_regclass('public.users') IS NOT NULL")
        if ($hasTables -eq 't' -and -not $replaces) {
            $users = Invoke-Program $psql @('-X', '-qAt', '-w', '-d', 'wikinatin', '-c', 'SELECT count(*) FROM users')
            if ($users -ne '0') { throw 'There is already a wiki here. To replace all of it, add --replace.' }
        }

        # Next to the old database, so that one is still there when something goes wrong.
        $env:PGOPTIONS = '-c client_min_messages=warning'
        Invoke-Program $psql @('-X', '-q', '-w', '-v', 'ON_ERROR_STOP=1', '-d', 'postgres', '-c', 'DROP DATABASE IF EXISTS wikinatin_restore')
        New-Database 'wikinatin_restore'
        Invoke-Program (Get-Postgres 'pg_restore') @('-w', '-d', 'wikinatin_restore', '--no-owner', '--exit-on-error', "$work\database.dump")
        Invoke-Program "$env:SystemRoot\System32\tar.exe" @('-xf', "$work\files.tar", '-C', $files)
        # What came out of the file gets the rights of its folder.
        Invoke-Program 'icacls.exe' @("$files\*", '/reset', '/t', '/c', '/q') | Out-Null
        Invoke-Program $psql @('-X', '-q', '-w', '-v', 'ON_ERROR_STOP=1', '-d', 'postgres', '-c', 'DROP DATABASE wikinatin WITH (FORCE)',
            '-c', 'ALTER DATABASE wikinatin_restore RENAME TO wikinatin')
    }
    finally {
        Remove-Item $work -Recurse -Force
    }

    Write-Host "Restored $(Split-Path $backup -Leaf). Now start the wiki: .\wikinatin start"
}

# The wiki keeps running until the new version is here and there is a backup.
function Update-Wiki([string] $file) {
    $work = Join-Path $data ".upgrade-$([Guid]::NewGuid().ToString('N'))"
    New-Item $work -ItemType Directory | Out-Null
    try {
        Protect-Item $work
        $zip = Join-Path $work 'new.zip'
        if ($file) { Copy-Item $file $zip }
        else { Invoke-Program "$env:SystemRoot\System32\curl.exe" @('-fL', '-o', $zip, 'https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin-windows.zip') }
        Expand-Archive $zip $work
        $new = Join-Path $work 'WikiNatin'
        if (-not (Test-Path (Join-Path $new 'WikiNatin.Web.exe'))) { throw 'That is not a wikinatin-windows.zip. Nothing was changed.' }
        Backup-Wiki

        Stop-Wiki
        # Makes the folder the same as the new one. Replacing the folder itself fails, because this window is open in it.
        & robocopy.exe $new $app /MIR /R:10 /W:1 /NP /NFL /NDL /NJH /NJS | Out-Host
        # Below 8 it worked.
        if ($LASTEXITCODE -ge 8) { throw 'Some files of the new version are not there yet, because the old ones are in use. Run the same command again.' }
        $global:LASTEXITCODE = 0 # Otherwise this command would answer that it failed.
    }
    finally {
        Remove-Item $work -Recurse -Force
    }

    Start-Wiki
    Write-Host 'Upgraded. Open the wiki to see that it works. If not, the Event Viewer says why.'
}

function Set-DailyBackup([string] $value) {
    if ($value -eq 'on') {
        # As Windows itself, so it also runs when nobody is signed in. A server that was off at that time catches up.
        Register-ScheduledTask $task -Force -User 'SYSTEM' -RunLevel Highest `
            -Action (New-ScheduledTaskAction "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" backup") `
            -Trigger (New-ScheduledTaskTrigger -Daily -At '1:00') `
            -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries) | Out-Null
        Write-Host 'Daily backups are on.'
    }
    elseif ($value -eq 'off') {
        if (Get-ScheduledTask $task -ErrorAction SilentlyContinue) { Unregister-ScheduledTask $task -Confirm:$false }
        Write-Host 'Daily backups are off.'
    }
    else { throw 'Use: .\wikinatin daily-backup on|off' }
}

function Invoke-App([string[]] $arguments) {
    $env:SettingsFile = $settings
    Push-Location $app
    try { Invoke-Program $program $arguments } finally { Pop-Location }
}

try {
    $user = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $user.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw "Open PowerShell with ""Run as administrator"".`n$usage" }

    switch ($args[0]) {
        'install' { Install-Wiki $args[1] $args[2] }
        'sign-in' { Set-SignIn $args[1] }
        'start' { Start-Wiki }
        'stop' { Stop-Wiki }
        'restart' { Stop-Wiki; Start-Wiki }
        'upgrade' { Update-Wiki $args[1] }
        'backup' { Backup-Wiki }
        'daily-backup' { Set-DailyBackup $args[1] }
        'restore' { Restore-Wiki $args[1] ($args[2] -eq '--replace') }
        'reset-password' { Invoke-App $args }
        'test-email' { Invoke-App $args }
        default { throw $usage }
    }
}
catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
