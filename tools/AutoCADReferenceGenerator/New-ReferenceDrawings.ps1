#Requires -Version 7.2
param(
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$CoreConsole,
    [Parameter(Mandatory)][string]$Template,
    [int[]]$StressCounts = @(1000, 10000, 50000, 100000)
)
$ErrorActionPreference = 'Stop'
$Output = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $Output) { throw 'Choose a new output directory for the reference suite.' }
New-Item -ItemType Directory -Path $Output | Out-Null
$CoreConsole = (Resolve-Path -LiteralPath $CoreConsole).Path
$Template = (Resolve-Path -LiteralPath $Template).Path
function Generate([string]$Name, [int]$Units, [string]$Geometry) {
    $folder = Join-Path $Output $Name
    New-Item -ItemType Directory -Path $folder | Out-Null
    Copy-Item -LiteralPath $Template -Destination "$folder/seed.dwt"
    $root = $folder.Replace('\', '/')
    $preamble = @'
(setq oldfd (getvar "FILEDIA"))
(setvar "FILEDIA" 0)
(setvar "INSUNITS" {UNITS})
(setq results (open "{ROOT}/reference.csv" "w"))
(write-line "case,handle,kind,length,area" results)
(defun row (key entity kind len area)
 (write-line (strcat key "," (cdr (assoc 5 (entget entity))) "," kind "," (rtos len 2 12) "," (rtos area 2 12)) results))
(defun area-row (key entity kind)
 (command "_.AREA" "_Object" entity)
 (row key entity kind (getvar "PERIMETER") (getvar "AREA")))
(defun line-row (key entity kind / data)
 (setq data (entget entity))
 (row key entity kind (distance (cdr (assoc 10 data)) (cdr (assoc 11 data))) 0.0))
'@
    $trailer = @'
(close results)
(command "_.DXFOUT" "{ROOT}/reference.dxf" "16")
(setvar "FILEDIA" oldfd)
._QUIT
_Y
'@
    $content = (($preamble, $Geometry, $trailer) -join [Environment]::NewLine).Replace('{ROOT}', $root).Replace('{UNITS}', "$Units")
    Set-Content -LiteralPath "$folder/generate.scr" -Value $content -Encoding ascii
    $arguments = @('/i', ('"{0}/seed.dwt"' -f $folder), '/s', ('"{0}/generate.scr"' -f $folder), '/l', 'en-US')
    $settings = @{FilePath=$CoreConsole; ArgumentList=$arguments; WorkingDirectory=$folder; WindowStyle='Hidden'
        RedirectStandardOutput="$folder/console.log"; PassThru=$true}
    $p = Start-Process @settings
    if (!$p.WaitForExit(90000)) {
        $p.Kill()
        $p.WaitForExit()
        throw "AutoCAD timed out on $Name."
    }
    if ($p.ExitCode -ne 0 -or !(Test-Path "$folder/reference.dxf") -or !(Test-Path "$folder/reference.csv")) {
        throw "AutoCAD did not generate $Name. See its console log."
    }
    if ((Get-Content "$folder/console.log" -Encoding Unicode -Raw) -match '(?m)^\s*;\s*error:') {
        throw "AutoCAD reported a script error for $Name."
    }
}

$basic = @'
(command "_.LINE" "_non" '(-3000 -4000 0) "_non" '(0 0 0) "")
(line-row "rotated-negative-line" (entlast) "line")
(command "_.RECTANG" "_non" '(100 100 0) "_non" '(4100 3100 0))
(area-row "rectangle" (entlast) "closed")
(command "_.CIRCLE" "_non" '(6000 5000 0) 1000)
(area-row "circle" (entlast) "closed")
(command "_.PLINE" "_non" '(10000 10000 0) "_non" '(14000 10000 0) "_non" '(14000 11000 0) "_non" '(11000 11000 0) "_non" '(11000 14000 0) "_non" '(10000 14000 0) "_Close")
(area-row "concave" (entlast) "closed")
(command "_.LINE" "_non" '(100000000 100000000 0) "_non" '(100003000 100004000 0) "")
(line-row "far-from-origin" (entlast) "line")
(command "_.LINE" "_non" '(20000 20000 0) "_non" '(23000 24000 12000) "")
(line-row "sloped-line" (entlast) "unsupported")
(setq arc (entmakex (list '(0 . "ARC") '(100 . "AcDbEntity") '(100 . "AcDbCircle") '(10 25000.0 21000.0 0.0) '(40 . 1000.0) '(100 . "AcDbArc") '(50 . 0.0) (cons 51 (/ pi 2.0)))))
(row "arc" arc "line" (* (cdr (assoc 40 (entget arc))) (/ pi 2.0)) 0.0)
(setq bulge (entmakex '((0 . "LWPOLYLINE") (100 . "AcDbEntity") (100 . "AcDbPolyline") (90 . 2) (70 . 1) (10 28000.0 20000.0) (42 . 1.0) (10 30000.0 20000.0) (42 . 0.0))))
(area-row "bulge" bulge "closed")
(entmakex '((0 . "ELLIPSE") (100 . "AcDbEntity") (100 . "AcDbEllipse") (10 30000.0 30000.0 0.0) (11 2000.0 0.0 0.0) (210 0.0 0.0 1.0) (40 . 0.5) (41 . 0.0) (42 . 6.283185307179586)))
(area-row "ellipse" (entlast) "unsupported")
'@
Generate 'geometry-mm' 4 $basic
$building = @'
(command "_.RECTANG" "_non" '(0 0 0) "_non" '(12000 8000 0))
(area-row "floor-plate" (entlast) "closed")
(command "_.RECTANG" "_non" '(230 230 0) "_non" '(6230 4230 0))
(area-row "room-outline" (entlast) "closed")
(command "_.LINE" "_non" '(6230 230 0) "_non" '(6230 4230 0) "")
(line-row "partition-axis" (entlast) "line")
(command "_.RECTANG" "_non" '(-3000 -2000 0) "_non" '(-1000 -500 0))
(area-row "footing-plan" (entlast) "closed")
(command "_.RECTANG" "_non" '(15000 0 0) "_non" '(16200 2400 0))
(area-row "glazing-elevation" (entlast) "closed")
'@
Generate 'building-measurement-sample' 4 $building
foreach ($unit in @(
    @{Name='mm'; Code=4; Length='5000'; Breadth='2000'},
    @{Name='cm'; Code=5; Length='500'; Breadth='200'},
    @{Name='m'; Code=6; Length='5'; Breadth='2'},
    @{Name='in'; Code=1; Length='196.8503937007874'; Breadth='78.740157480315'},
    @{Name='ft'; Code=2; Length='16.4041994750656'; Breadth='6.56167979002625'},
    @{Name='unitless'; Code=0; Length='5'; Breadth='2'}
)) {
    $geometry = @'
(command "_.LINE" "_non" '(0 0 0) "_non" '({L} 0 0) "")
(line-row "physical-length" (entlast) "line")
(command "_.RECTANG" "_non" '(0 1 0) "_non" (list {L} (+ 1 {B}) 0))
(area-row "physical-area" (entlast) "closed")
'@
    Generate "units-$($unit.Name)" $unit.Code ($geometry.Replace('{L}', $unit.Length).Replace('{B}', $unit.Breadth))
}
foreach ($count in $StressCounts) {
    if ($count -lt 1 -or $count -gt 1000000) { throw 'Stress counts must be between 1 and 1,000,000.' }
    $geometry = @'
(setq i 0)
(repeat {COUNT}
 (entmakex (list '(0 . "LINE") (cons 10 (list i 0 0)) (cons 11 (list i 10 0))))
 (setq i (1+ i)))
'@
    Generate "stress-$count" 4 ($geometry.Replace('{COUNT}', "$count"))
}
Write-Output $Output
