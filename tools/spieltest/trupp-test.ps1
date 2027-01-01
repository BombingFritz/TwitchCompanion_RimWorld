# SPDX-License-Identifier: AGPL-3.0-or-later
# Automatischer Spieltest eines Dulli-Trupps gegen die Attrappe (Anleitung und Grenzen: docs/SPIELTEST.md).
# Aufruf:  tools\spieltest\trupp-test.ps1 -Trupp Raubzwerge -Spiel <RimWorld-Ordner> -Testordner <eigener Datenordner>
# Kauft im Schnelltest so lange $Dullitrupp, bis die gewünschte Variante kommt, beobachtet sie über die automatischen
# Speicherstände und prüft auf die Fehler, die bisher vorkamen. Ergebnis: Liste mit ok/FEHLER, Exitcode = Zahl der Fehler.
param(
    [ValidateSet('Raubzwerge', 'Wilderer', 'Amerikaner')][string]$Trupp = 'Raubzwerge',
    [string]$Spiel = $env:RIMWORLD_DIR,
    [string]$Testordner = $env:RIMWORLD_TEST,
    [int]$Port = 3999,
    # So viele Käufe je Karte und so viele Karten; die Variante wird ausgelost, und nicht jede Karte hat erreichbares Erz.
    [int]$Kaeufe = 14,
    [int]$Karten = 3,
    # So lange wird der Trupp nach der Ankunft höchstens beobachtet.
    [int]$Minuten = 12,
    # Die selbst gebaute Mod aus dem Repository für den Test einsetzen (DLL, Defs, Sprachdateien); danach kommt die vorherige zurück.
    [switch]$EigeneDll,
    # Vorher im Laden von RICS 150 Chemfuel kaufen (nur für Amerikaner sinnvoll): Dann holen sie es, sonst lassen sie das Buch da.
    [switch]$Chemfuel
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'spieltest.ps1') -Spiel $Spiel -Testordner $Testordner -Port $Port

# Woran man den Trupp im Speicherstand erkennt (Kleidung bleibt auch Toten) und wie groß er sein darf.
$plan = @{
    Raubzwerge = @{ Kleidung = 'Apparel_FlakVest', 'Apparel_SimpleHelmet'; Min = 3; Max = 5 }
    Wilderer   = @{ Kleidung = 'Apparel_FlakVest', 'Apparel_Duster', 'Apparel_CowboyHat'; Min = 2; Max = 3 }
    Amerikaner = @{ Kleidung = 'Apparel_FlakVest', 'Apparel_FlakPants', 'Apparel_FlakJacket'; Min = 2; Max = 4 }
}[$Trupp]

$script:Fehler = 0
function Test-Punkt([string]$Text, [bool]$Ok, [string]$Befund = '') {
    if (-not $Ok) { $script:Fehler++ }
    $zeile = $(if ($Ok) { 'ok      ' } else { 'FEHLER  ' }) + $Text
    if ($Befund) { $zeile += ": $Befund" }
    Write-Output $zeile
}
function Get-Trupp($Stand) { @(Get-Menschen $Stand | Where-Object { $m = $_; $m.Art -eq 'Villager' -and -not ($plan.Kleidung | Where-Object { $m.Kleidung -notcontains $_ }) }) }

$mod = Join-Path $Spiel 'Mods\TwitchCompanion_RimWorld'
$dll = Join-Path $mod '1.6\Assemblies\TwitchCompanion.RimWorld.dll'
$sicherung = Join-Path $Testordner '_Mod-vor-test' # außerhalb von Mods, sonst lädt das Spiel beide
$laden = Join-Path $Testordner 'Config\CAP_ChatInteractive\StoreItems.json'
$vorher = Get-EchteDaten
try {
    if (Get-Process | Where-Object { $_.ProcessName -like 'RimWorld*' }) { throw 'RimWorld läuft schon.' }
    if ($EigeneDll) {
        if (Test-Path $sicherung) { throw "Dort liegt noch die Mod eines abgebrochenen Tests: $sicherung. Erst zurücklegen." }
        Move-Item $mod $sicherung
        [void](New-Item -ItemType Directory $mod)
        foreach ($n in 'About', '1.6', 'Defs', 'Languages', 'Sounds', 'Textures', 'LoadFolders.xml', 'LICENSE') { Copy-Item (Join-Path $script:Lauf.Repo $n) $mod -Recurse }
    }
    if ($Chemfuel) {
        Copy-Item $laden "$laden.vor-test" -Force
        $json = [IO.File]::ReadAllText($laden)
        $neu = [regex]::Replace($json, '("Chemfuel":\s*\{[^}]*?"Enabled":\s*)false', '${1}true')
        [IO.File]::WriteAllText($laden, $neu, $script:Utf8)
    }
    "Getestete Mod: $((Get-Item $dll).VersionInfo.ProductVersion), DLL vom $((Get-Item $dll).LastWriteTime)"
    Set-Testeinstellungen
    Start-Attrappe

    # ── Trupp holen ──
    $da = $false
    for ($k = 1; $k -le $Karten -and -not $da; $k++) {
        Start-Testspiel
        Send-Chat 'anna' 'hallo'; Start-Sleep 3 # erst schreiben, sonst landet das Geld auf einem Eintrag ohne Twitch-ID
        Send-Chat 'anna' '!givecoins anna 100000' -Mod; Start-Sleep 4
        if ($Chemfuel) { Send-Chat 'anna' '!buy Chemfuel 150' -Mod; Start-Sleep 8; "Chemfuel gekauft: $((Get-Gesendet 1) -join ' ')" }
        for ($n = 1; $n -le $Kaeufe -and -not $da; $n++) {
            $alt = @(Find-Log 'Dulli-Trupp: \d').Count
            $bezahlt = @(Find-Log 'Dulli-Trupp gekauft').Count
            Send-Chat 'anna' '$Dullitrupp' -Mod
            Start-Sleep 18
            if ($script:Lauf.Prozess.HasExited) { throw 'Das Spiel hat sich beendet.' }
            if (@(Find-Log 'Dulli-Trupp gekauft').Count -le $bezahlt) { throw "Kauf $n kam nicht durch. Letzte Antwort: $(Get-Gesendet 1)" }
            $zeilen = @(Find-Log 'Dulli-Trupp: \d')
            if ($zeilen.Count -gt $alt) { $da = $zeilen[-1] -match $Trupp }
        }
        if (-not $da) { "Karte ${k}: $Trupp kam in $Kaeufe Käufen nicht."; Stop-Testspiel }
    }
    if (-not $da) { throw "$Trupp kam auf $Karten Karten nicht. Zufall, oder die Karten geben es nicht her; notfalls Testknopf in den Mod-Einstellungen." }
    $ankunft = Get-Date
    "$Trupp sind da, Karte $($k - 1)."

    # ── Beobachten ──
    $gesehen = @{}; $leute = @{}; $erster = $null; $abbau = @{}; $letzter = $null
    while ((Get-Date) -lt $ankunft.AddMinutes($Minuten)) {
        Start-Sleep 5
        foreach ($stand in Get-NeueStaende $ankunft $gesehen) {
            $letzter = $stand
            $jetzt = Get-Trupp $stand.Xml
            if (-not $erster -and $jetzt.Count) { $erster = $jetzt }
            foreach ($id in @($leute.Keys)) { if ($leute[$id].Ort -eq 'Karte' -and $jetzt.Id -notcontains $id) { $leute[$id].Ort = 'weg' } } # das Spiel räumt Abgereiste irgendwann auf
            foreach ($p in $jetzt) { $leute[$p.Id] = $p; if ($p.Auftrag -eq 'Mine') { $abbau[$p.Pos] = $true } }
            "  $($stand.Name) Tick $($stand.Tick): " + (($jetzt | ForEach-Object { "$($_.Ort) $($_.Pos) $($_.Auftrag) [$(($_.Tasche + $_.Traegt) -join ',')]" }) -join ' | ')
        }
        if ($leute.Count -and -not ($leute.Values | Where-Object { $_.Ort -eq 'Karte' })) { break }
        if ($script:Lauf.Prozess.HasExited) { break }
    }

    # ── Auswerten ──
    ''
    Test-Punkt 'Spiel läuft noch' (-not $script:Lauf.Prozess.HasExited)
    $patches = @(Find-Log 'Patches an RICS gesetzt')
    Test-Punkt 'Patches gesetzt' ($patches.Count -gt 0)
    $schlimm = @(Find-Log '\sERROR\s|Exception')
    Test-Punkt 'keine Fehlerzeile im Log' ($schlimm.Count -eq 0) ($schlimm | Select-Object -First 1)
    $verweis = @(Find-Log 'not deep-saved')
    Test-Punkt 'keine verwaisten Verweise beim Speichern' ($verweis.Count -eq 0) ($verweis | Select-Object -First 1)
    if (-not $erster) { Test-Punkt 'Trupp im Speicherstand gefunden' $false }
    else {
        Test-Punkt "Größe $($plan.Min) bis $($plan.Max)" ($erster.Count -ge $plan.Min -and $erster.Count -le $plan.Max) "$($erster.Count)"
        $untauglich = @($erster | Where-Object { $_.Verwirrt -eq 'WanderConfused' -or ($_.Krank -match '^(Dementia|Alzheimers|Frail|BadBack)$') })
        Test-Punkt 'niemand verwirrt oder gebrechlich' ($untauglich.Count -eq 0)
        $rest = @($leute.Values | Where-Object { $_.Ort -eq 'Karte' })
        Test-Punkt 'alle haben die Karte verlassen' ($rest.Count -eq 0) "$($rest.Count) noch da"
        $verluste = @(Find-Log 'ziehen nach Verlusten ab')
        if ($verluste.Count) { 'Hinweis  Trupp hatte Verluste und floh; Beute und gemeinsamer Abzug nicht auswertbar, Test wiederholen.' }
        elseif ($Trupp -eq 'Raubzwerge') {
            $abzug = @(Find-Log 'Raubzwerge ziehen gemeinsam ab, (\d+) von (\d+) mit Erz')
            $voll = $abzug.Count -and $abzug[-1] -match 'ab, (\d+) von (\d+) mit Erz' -and $Matches[1] -eq $Matches[2] -and [int]$Matches[2] -eq $erster.Count
            Test-Punkt 'alle gemeinsam und mit Erz abgezogen' ([bool]$voll) $(if ($abzug.Count) { ($abzug[-1] -split '\] ')[-1] } else { 'keine Meldung im Log' })
            $weg = @($leute.Values | Where-Object { $_.Ort -eq 'weg' -and $_.WegSeit -ge 0 } | ForEach-Object { $_.WegSeit } | Sort-Object)
            if ($weg.Count -gt 1) { Test-Punkt 'Karte fast gleichzeitig verlassen (600 Ticks)' (($weg[-1] - $weg[0]) -le 600) "$($weg[-1] - $weg[0]) Ticks" }
            $sorten = 'Steel', 'Silver', 'Gold', 'Uranium', 'Jade', 'Plasteel', 'ComponentIndustrial'
            $liegt = @($letzter.Xml.SelectNodes('//maps/li/things/*') | Where-Object {
                    $stapel = $_; $sorten -contains (Get-Wert $stapel 'def') -and (Get-Wert $stapel 'forbidden') -eq 'True' -and
                    ($abbau.Keys | Where-Object { $a = $_.Trim('()') -split ','; $b = (Get-Wert $stapel 'pos').Trim('()') -split ','; [Math]::Abs([int]$a[0] - [int]$b[0]) -le 4 -and [Math]::Abs([int]$a[2] - [int]$b[2]) -le 4 })
                })
            $felder = $liegt.Count + @($leute.Values | Where-Object { $_.Tasche }).Count
            Test-Punkt "ein bis 2 Felder je Zwerg" ($felder -ge 1 -and $felder -le 2 * $erster.Count) "etwa $felder Felder, $($erster.Count) Zwerge"
        }
        elseif ($Trupp -eq 'Amerikaner') {
            $getragen = @(Find-Log 'Amerikaner trägt Chemfuel')
            $buch = @(Find-Log 'Amerikaner lassen ein Buch da')
            if ($Chemfuel) {
                Test-Punkt 'Chemfuel mitgenommen' ($getragen.Count -gt 0) "$($getragen.Count) von $($erster.Count)"
                Test-Punkt 'kein Buch, weil es Chemfuel gab' ($buch.Count -eq 0)
            }
            else {
                Test-Punkt 'Buch dagelassen' ($buch.Count -eq 1 -and $getragen.Count -eq 0)
                $liegt = @($letzter.Xml.SelectNodes("//maps/li/things/thing[title='Freiheit & Demokratie' and quality='Poor']"))
                Test-Punkt 'Buch liegt im Speicherstand auf der Karte' ($liegt.Count -eq 1) "$($liegt.Count)"
            }
        }
        else {
            $beute = @(Find-Log 'Wilderer nimmt seine Beute mit')
            Test-Punkt 'Beute gemacht' ($beute.Count -gt 0) "$($beute.Count) von $($erster.Count)"
            $abzug = @(Find-Log 'Wilderer brechen gemeinsam auf, (\d+) von (\d+) mit Beute')
            Test-Punkt 'einmal gemeinsam aufgebrochen' ($abzug.Count -eq 1) $(if ($abzug.Count) { ($abzug[-1] -split '\] ')[-1] } else { 'keine Meldung im Log' })
        }
    }
}
finally {
    Stop-Testspiel
    Stop-Attrappe
    Restore-Testeinstellungen
    if ($Chemfuel -and (Test-Path "$laden.vor-test")) { Move-Item "$laden.vor-test" $laden -Force }
    if ($EigeneDll -and (Test-Path $sicherung)) {
        if (Test-Path $mod) { Remove-Item $mod -Recurse -Force }
        Move-Item $sicherung $mod
    }
}
$anders = @(Compare-EchteDaten $vorher)
Test-Punkt 'echte Einstellungen und Spielstände unverändert' ($anders.Count -eq 0) ($anders -join ', ')
"$script:Fehler Fehler"
exit $script:Fehler
