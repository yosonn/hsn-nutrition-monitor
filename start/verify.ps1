param([string]$WebUrl,[int]$VisionPort)
$ErrorActionPreference='Stop'
$origin="http://127.0.0.1:$VisionPort"
$headers=@{'x-api-key'=$env:QWENVLM_API_KEY}
$pair=Get-Item 'WEB_HSN/src/WEB_HSN/wwwroot/samples/before.jpg','WEB_HSN/src/WEB_HSN/wwwroot/samples/after.jpg'
function Assert-Result($ok,$label) {
    if (!$ok) {throw "FAIL: $label"}
    Write-Host "PASS $label"
}
$health=Invoke-RestMethod "$origin/health"
Assert-Result ($health.ok -and $health.localReview) 'Vision and ONNX'
$rejected=Invoke-WebRequest "$origin/predict" -Method Post -SkipHttpErrorCheck
Assert-Result ($rejected.StatusCode -eq 401) 'Reject unauthenticated requests'
$invalid=Invoke-WebRequest "$origin/predict" -Headers $headers -Method Post -Form @{image=(Get-Item "$PSScriptRoot/../vision/package.json")} -SkipHttpErrorCheck
Assert-Result ($invalid.StatusCode -eq 415) 'Reject non-image upload'
$timer=[Diagnostics.Stopwatch]::StartNew()
$meal=Invoke-RestMethod "$origin/predict" -Headers $headers -Method Post -Form @{image=$pair[0]} -TimeoutSec 310
Assert-Result ($meal.ingredients.Count -gt 0 -and $meal.weight -gt 0) "Recognize before.jpg ($([int]$timer.Elapsed.TotalSeconds) s)"
Write-Host ($meal.ingredients -join ' / ') $meal.weight 'g'
$timer.Restart()
$left=Invoke-RestMethod "$origin/predict-leftover" -Headers $headers -Method Post -Form @{
    before=$pair[0]; after=$pair[1]; foods=(ConvertTo-Json -InputObject $meal.ingredients -Compress)
} -TimeoutSec 310
Assert-Result ($left.status -eq 'estimated' -and $null -ne $left.remainingPercent -and
    $left.remainingPercent -ge 0 -and $left.remainingPercent -le 100 -and
    $left.componentPercents.Count -eq $meal.ingredients.Count) "Compare after.jpg ($([int]$timer.Elapsed.TotalSeconds) s)"
$login=Invoke-WebRequest "$WebUrl/login"
Assert-Result ($login.StatusCode -eq 200 -and $login.Content -match 'login') 'Login page'
Write-Host '網站與影像服務自我檢查通過。第一次使用請依 README 另測儲存和背景分析。'
