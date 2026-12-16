# Opens the public address Paymob uses to reach the API on this machine (port 5031).
# First run: creates your own free Dev Tunnel and saves its webhook address in User Secrets. Later runs reuse it.
# Anyone who knows the address can reach the API while this runs, so stop it with Ctrl+C when you are done.
param([string]$Name = 'feedforward-api')

$ErrorActionPreference = 'Stop'
$port = 5031

function Assert-Success($step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed (exit code $LASTEXITCODE)." }
}

if (-not (Get-Command devtunnel -ErrorAction SilentlyContinue)) {
    throw 'devtunnel is not installed. Run: winget install Microsoft.devtunnel   then open a new terminal.'
}

if ((devtunnel user show | Out-String) -notmatch 'Logged in as') {
    devtunnel user login --github
    Assert-Success 'Sign in'
}

$list = devtunnel list --json | Out-String | ConvertFrom-Json
Assert-Success 'Listing your tunnels'
$id = $list.tunnels | ForEach-Object { $_.tunnelId } | Where-Object { $_ -like "$Name*" } | Select-Object -First 1

if (-not $id) {
    # Tunnel names are shared by everyone, so each developer gets a random ending.
    $id = "$Name-$(Get-Random -Minimum 100000 -Maximum 999999)"
    devtunnel create $id --allow-anonymous | Out-Null
    Assert-Success 'Creating the tunnel'
    devtunnel port create $id --port-number $port --protocol http | Out-Null
    Assert-Success 'Adding the port'
}

# Host first, then read the public address of the port.
$hosting = Start-Process devtunnel -ArgumentList 'host', $id -NoNewWindow -PassThru
try {
    $uri = $null
    for ($i = 0; $i -lt 30 -and -not $uri -and -not $hosting.HasExited; $i++) {
        Start-Sleep -Seconds 1
        $tunnel = (devtunnel show $id --json | Out-String | ConvertFrom-Json).tunnel
        $uri = ($tunnel.ports | Where-Object { $_.portNumber -eq $port }).portUri
    }
    if (-not $uri) { throw "The tunnel $id did not give an address for port $port." }

    $webhook = "$($uri.TrimEnd('/'))/api/v1/payments/paymob/webhook"
    dotnet user-secrets set 'Paymob:NotificationUrl' $webhook --project "$PSScriptRoot/FeedForward.API" | Out-Null
    Assert-Success 'Saving Paymob:NotificationUrl'
    Write-Host "`nWebhook address saved: $webhook"
    Write-Host 'Start (or restart) the API now: dotnet run --project FeedForward.API --launch-profile http'
    Write-Host 'Press Ctrl+C to stop the tunnel.'
    $hosting.WaitForExit()
}
finally {
    if (-not $hosting.HasExited) { $hosting.Kill() }
}
