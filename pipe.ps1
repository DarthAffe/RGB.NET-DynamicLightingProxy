# Sends one command to the running proxy and prints the answer.
# Commands: status | color <r> <g> <b> | cycle | quit
param([Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)][string[]]$Command)

$pipe = New-Object System.IO.Pipes.NamedPipeClientStream(".", "RGB.NET.DynamicLightingProxy", [System.IO.Pipes.PipeDirection]::InOut)
$pipe.Connect(2000)
try {
    $writer = New-Object System.IO.StreamWriter($pipe, (New-Object System.Text.UTF8Encoding($false)))
    $writer.AutoFlush = $true
    $writer.WriteLine($Command -join " ")
    $reader = New-Object System.IO.StreamReader($pipe)
    $reader.ReadToEnd()
}
finally {
    $pipe.Dispose()
}
