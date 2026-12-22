# Sends a single JSON command to a running ArrowDeck instance started with ARROWDECK_TEST_BRIDGE=1.
# Usage (in-process): & scripts\Invoke-DiagnosticCommand.ps1 -Command '{"cmd":"ping"}'
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Command,
    [int]$TimeoutMs = 15000
)

$ErrorActionPreference = 'Stop'
$sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$pipeName = "ArrowDeck.TestBridge.$sid"

$client = New-Object System.IO.Pipes.NamedPipeClientStream(
    ".",
    $pipeName,
    [System.IO.Pipes.PipeDirection]::InOut,
    [System.IO.Pipes.PipeOptions]::Asynchronous)
try {
    $client.Connect($TimeoutMs)
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $payload = $utf8NoBom.GetBytes($Command + "`n")
    $client.Write($payload, 0, $payload.Length)
    $client.Flush()

    $ms = New-Object System.IO.MemoryStream
    $buf = New-Object byte[] 65536
    while ($true) {
        $task = $client.ReadAsync($buf, 0, $buf.Length)
        if (-not $task.Wait($TimeoutMs)) {
            throw "Timed out waiting for response from ArrowDeck diagnostic pipe."
        }
        $read = $task.Result
        if ($read -le 0) { throw "Diagnostic pipe closed before response." }
        $ms.Write($buf, 0, $read)
        $text = $utf8NoBom.GetString($ms.ToArray())
        $idx = $text.IndexOf("`n")
        if ($idx -ge 0) {
            Write-Output $text.Substring(0, $idx).TrimEnd("`r")
            return
        }
    }
} finally {
    $client.Dispose()
}
