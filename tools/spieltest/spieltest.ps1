# SPDX-License-Identifier: AGPL-3.0-or-later
# Helfer für Spieltests gegen die Attrappe (Anleitung: docs/SPIELTEST.md). Windows PowerShell 5.1.
# Einbinden:  . tools\spieltest\spieltest.ps1 -Spiel <RimWorld-Ordner> -Testordner <eigener Datenordner>
# Beide Angaben gehen auch über die Umgebungsvariablen RIMWORLD_DIR und RIMWORLD_TEST.
# Die Datei braucht ein BOM (UTF-8), sonst liest PowerShell 5.1 die Umlaute falsch.
param(
    [string]$Spiel = $env:RIMWORLD_DIR,
    [string]$Testordner = $env:RIMWORLD_TEST,
    [int]$Port = 3999
)

if (-not $Spiel -or -not (Test-Path (Join-Path $Spiel 'RimWorld.exe'))) { throw 'RimWorld-Ordner fehlt: -Spiel oder RIMWORLD_DIR angeben.' }
if (-not $Testordner -or -not (Test-Path (Join-Path $Testordner 'Config'))) { throw 'Testordner mit kopierter Config fehlt: -Testordner oder RIMWORLD_TEST angeben (docs/SPIELTEST.md).' }
if ($Port -eq 3000) { throw 'Port 3000 gehört dem echten Server.' }

$script:EchteDaten = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios'
if ([IO.Path]::GetFullPath($Testordner).TrimEnd('\') -eq $script:EchteDaten) { throw 'Der Testordner darf nicht der echte Datenordner sein.' }

$script:Lauf = @{
    Spiel = $Spiel; Ordner = $Testordner; Url = "http://localhost:$Port"
    # Das Log landet auch mit -savedatafolder im echten Log-Ordner.
    Log = Join-Path $script:EchteDaten 'Logs\Player.log'
    Repo = Split-Path (Split-Path $PSScriptRoot)
    Prozess = $null; Attrappe = $null; Gesichert = $false
}
$script:ModConfig = Join-Path $Testordner 'Config\Mod_TwitchCompanion_RimWorld_TwitchCompanionMod.xml'
$script:Prefs = Join-Path $Testordner 'Config\Prefs.xml'
$script:Utf8 = New-Object Text.UTF8Encoding($false)

# ── Attrappe ────────────────────────────────────────────────

function Start-Attrappe {
    $script:Lauf.Attrappe = Start-Process node -ArgumentList "`"$(Join-Path $script:Lauf.Repo 'tools\attrappe-server.mjs')`"", $Port -WindowStyle Hidden -PassThru
    for ($i = 0; $i -lt 20; $i++) { Start-Sleep -Milliseconds 500; try { [void](Invoke-RestMethod "$($script:Lauf.Url)/attrappe/status"); return } catch { } }
    throw 'Attrappe antwortet nicht.'
}

function Stop-Attrappe { if ($script:Lauf.Attrappe -and -not $script:Lauf.Attrappe.HasExited) { Stop-Process -Id $script:Lauf.Attrappe.Id }; $script:Lauf.Attrappe = $null }

function Send-Attrappe([string]$Pfad, $Daten) {
    $bytes = [Text.Encoding]::UTF8.GetBytes(($Daten | ConvertTo-Json -Compress -Depth 5))
    Invoke-RestMethod -Method Post "$($script:Lauf.Url)$Pfad" -ContentType 'application/json' -Body $bytes
}

<# Chatnachricht eines erfundenen Zuschauers. Mit -Mod umgeht sie die Grenzen für Zuschauer. #>
function Send-Chat([string]$Login, [string]$Text, [int]$Id = 4001, [switch]$Mod) {
    $o = @{ login = $Login; text = $Text; userId = "$Id" }
    if ($Mod) { $o.badges = @{ moderator = $true } }
    [void](Send-Attrappe '/attrappe/chat' $o)
}

function Get-Gesendet([int]$Anzahl = 10) { (Invoke-RestMethod "$($script:Lauf.Url)/attrappe/sent") | ForEach-Object { $_ } | Select-Object -Last $Anzahl | ForEach-Object { "$($_.at) $($_.message)" } }

# ── Einstellungen im Testordner ─────────────────────────────

function Set-XmlWert([string]$Text, [string]$Name, [string]$Wert) {
    $Text = $Text -replace "\s*<$Name>[^<]*</$Name>", ''
    $Text -replace '(<ModSettings [^>]*>)', "`$1<$Name>$Wert</$Name>"
}

<# Keine Abklingzeit, kurzes Beitrittsfenster, keine Abstimmungen, alle 6000 Ticks ein Speicherstand. Restore-Testeinstellungen nimmt es zurück. #>
function Set-Testeinstellungen {
    Copy-Item $script:ModConfig "$($script:ModConfig).vor-test" -Force
    Copy-Item $script:Prefs "$($script:Prefs).vor-test" -Force
    $script:Lauf.Gesichert = $true
    $x = [IO.File]::ReadAllText($script:ModConfig)
    foreach ($w in @(@('dulliCooldownMinutes', '0'), @('dulliWindowSeconds3', '15'), @('dulliStrengthFactor', '1'), @('eventVotes', 'False'))) { $x = Set-XmlWert $x $w[0] $w[1] }
    [IO.File]::WriteAllText($script:ModConfig, $x, $script:Utf8)
    $p = [IO.File]::ReadAllText($script:Prefs) -replace '<autosaveIntervalDays>[^<]*<', '<autosaveIntervalDays>0.1<' -replace '<runInBackground>[^<]*<', '<runInBackground>True<'
    [IO.File]::WriteAllText($script:Prefs, $p, $script:Utf8)
}

function Restore-Testeinstellungen {
    if (-not $script:Lauf.Gesichert) { return }
    foreach ($f in $script:ModConfig, $script:Prefs) { if (Test-Path "$f.vor-test") { Move-Item "$f.vor-test" $f -Force } }
    $script:Lauf.Gesichert = $false
}

# ── Spiel ───────────────────────────────────────────────────

<# Startet eine Schnelltest-Karte und wartet, bis die Mod mit der Attrappe verbunden ist. Nie minimiert starten: Das Spiel stürzt dann ab. #>
function Start-Testspiel {
    if (Get-Process | Where-Object { $_.ProcessName -like 'RimWorld*' }) { throw 'RimWorld läuft schon.' }
    if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { throw 'Steam läuft nicht; ohne Steam fehlen Harmony und RICS.' }
    $script:Lauf.Prozess = Start-Process (Join-Path $script:Lauf.Spiel 'RimWorld.exe') -WorkingDirectory $script:Lauf.Spiel -PassThru `
        -ArgumentList "-savedatafolder=`"$($script:Lauf.Ordner)`"", '-quicktest', "-twitchcompanion-server=$($script:Lauf.Url)"
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep 3
        if ($script:Lauf.Prozess.HasExited) { throw 'Das Spiel hat sich beim Start beendet; Log ansehen.' }
        if (@((Invoke-RestMethod "$($script:Lauf.Url)/attrappe/status").streams).Count -gt 0) { Start-Sleep 12; return }
    }
    throw 'Die Mod hat sich nicht mit der Attrappe verbunden.'
}

<# Beendet nur das selbst gestartete Testspiel. #>
function Stop-Testspiel {
    if ($script:Lauf.Prozess -and -not $script:Lauf.Prozess.HasExited) { Stop-Process -Id $script:Lauf.Prozess.Id; Start-Sleep 4 }
    $script:Lauf.Prozess = $null
}

<# Das Spiel hält das Log offen, deshalb mit geteiltem Zugriff lesen. #>
function Read-Spiellog {
    $s = [IO.File]::Open($script:Lauf.Log, 'Open', 'Read', 'ReadWrite,Delete')
    $r = New-Object IO.StreamReader($s, [Text.Encoding]::UTF8)
    try { $r.ReadToEnd() -split "`r?`n" } finally { $r.Close() }
}

function Find-Log([string]$Muster) { @(Read-Spiellog | Where-Object { $_ -match $Muster }) }

# ── Speicherstände ──────────────────────────────────────────

<# Speicherstand als XML; das Spiel packt ihn je nach Einstellung mit gzip. #>
function Read-Stand([string]$Pfad) {
    $b = [IO.File]::ReadAllBytes($Pfad)
    if ($b[0] -eq 0x1f -and $b[1] -eq 0x8b) {
        $gz = New-Object IO.Compression.GZipStream((New-Object IO.MemoryStream(, $b)), [IO.Compression.CompressionMode]::Decompress)
        $text = (New-Object IO.StreamReader($gz, [Text.Encoding]::UTF8)).ReadToEnd()
    }
    else { $text = [Text.Encoding]::UTF8.GetString($b).TrimStart([char]0xFEFF) }
    $d = New-Object Xml.XmlDocument
    $d.LoadXml($text)
    $d
}

function Get-Wert($Knoten, [string]$Pfad) { $k = $Knoten.SelectSingleNode($Pfad); if ($k) { $k.InnerText } else { '' } }
function Get-Defs($Knoten, [string]$Pfad) { @($Knoten.SelectNodes($Pfad) | ForEach-Object { $_.InnerText }) }

<# Alle Menschen des Stands, auch wer die Karte verlassen hat (worldPawns) oder tot ist. #>
function Get-Menschen([Xml.XmlDocument]$Stand) {
    foreach ($p in $Stand.SelectNodes("//maps/li/things/*[@Class='Pawn' and def='Human'] | //worldPawns/pawnsAlive/li[def='Human'] | //worldPawns/pawnsDead/li[def='Human']")) {
        $ort = switch ($p.ParentNode.Name) { 'things' { 'Karte' } 'pawnsDead' { 'tot' } default { 'weg' } }
        $zustand = Get-Wert $p 'healthTracker/healthState'
        [pscustomobject]@{
            Id       = Get-Wert $p 'id'
            Art      = Get-Wert $p 'kindDef'
            Ort      = $ort
            Pos      = Get-Wert $p 'pos'
            Auftrag  = Get-Wert $p 'jobs/curJob/def'
            Ziel     = Get-Wert $p 'jobs/curJob/targetA'
            Waffe    = (Get-Defs $p 'equipment/equipment/innerList/li/def') -join ','
            Kleidung = Get-Defs $p 'apparel/wornApparel/innerList/li/def'
            Tasche   = Get-Defs $p 'inventory/innerContainer/innerList/li/def'
            Traegt   = Get-Defs $p 'carryTracker/innerContainer/innerList/li/def'
            Krank    = Get-Defs $p 'healthTracker/hediffSet/hediffs/li/def'
            Verwirrt = Get-Wert $p 'mindState/mentalStateHandler/curState/def'
            Zustand  = $(if ($zustand) { $zustand } else { 'Mobile' })
            WegSeit  = [int]$(if ($w = Get-Wert $p 'despawnedTick') { $w } else { -1 })
        }
    }
}

<# Gibt neue automatische Speicherstände aus, sobald sie fertig geschrieben sind. -Gesehen merkt sich, was schon kam. #>
function Get-NeueStaende([datetime]$Seit, [hashtable]$Gesehen) {
    foreach ($f in Get-ChildItem (Join-Path $script:Lauf.Ordner 'Saves') -Filter 'Autosave*.rws' | Where-Object { $_.LastWriteTime -gt $Seit } | Sort-Object LastWriteTime) {
        if ($Gesehen[$f.LastWriteTime.Ticks]) { continue }
        Start-Sleep 3
        $Gesehen[$f.LastWriteTime.Ticks] = $true
        $d = Read-Stand $f.FullName
        [pscustomobject]@{ Name = $f.BaseName; Tick = [int](Get-Wert $d '//tickManager/ticksGame'); Xml = $d }
    }
}

# ── Echte Daten schützen ────────────────────────────────────

<# Prüfsummen der echten Einstellungen und Spielstände. Vor dem Test speichern, danach mit Compare-EchteDaten vergleichen. #>
function Get-EchteDaten {
    Get-ChildItem (Join-Path $script:EchteDaten 'Config'), (Join-Path $script:EchteDaten 'Saves') -Recurse -File -ErrorAction SilentlyContinue |
        Get-FileHash | Select-Object Hash, Path
}

function Compare-EchteDaten($Vorher) {
    $alt = @{}
    foreach ($e in $Vorher) { $alt[$e.Path] = $e.Hash }
    foreach ($e in Get-EchteDaten) { if ($alt[$e.Path] -ne $e.Hash) { "geändert: $(Split-Path $e.Path -Leaf)" }; $alt.Remove($e.Path) }
    foreach ($p in $alt.Keys) { "fehlt: $(Split-Path $p -Leaf)" }
}
