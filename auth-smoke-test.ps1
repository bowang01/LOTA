$ErrorActionPreference = 'Stop'
$values = @{}
Get-Content .env | Where-Object { $_ -match '^(ADMIN_EMAIL|ADMIN_PASSWORD)=' } | ForEach-Object {
    $parts = $_ -split '=', 2
    $values[$parts[0]] = $parts[1]
}
$base = 'http://localhost:3000'
$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
function Request($method, $path, $body, $token) {
    $args = @{ Uri = "$base$path"; Method = $method; WebSession = $session; UseBasicParsing = $true; ErrorAction = 'Stop' }
    if ($null -ne $body) { $args.ContentType = 'application/json'; $args.Body = ($body | ConvertTo-Json -Compress) }
    if ($token) { $args.Headers = @{ 'X-CSRF-TOKEN' = $token } }
    try { return Invoke-WebRequest @args } catch {
        if ($_.Exception.Response) { return $_.Exception.Response }
        throw
    }
}
function Status($result) { return [int]$result.StatusCode }
function Expect($label, $actual, $expected) {
    if ($actual -ne $expected) { throw "$label`: expected $expected, got $actual" }
    Write-Output "$label`: $actual"
}
Expect 'Anonymous session' (Status (Request GET '/api/auth/me' $null $null)) 401
Expect 'Anonymous admin data' (Status (Request GET '/api/admin/courses' $null $null)) 401
Expect 'Anonymous colleges' (Status (Request GET '/api/colleges' $null $null)) 401
Expect 'Anonymous school administration' (Status (Request GET '/api/school/colleges' $null $null)) 401
$credentials = @{ email = $values.ADMIN_EMAIL; password = $values.ADMIN_PASSWORD; rememberMe = $false }
Expect 'Missing CSRF' (Status (Request POST '/api/auth/login' $credentials $null)) 400
$csrf = (Request GET '/api/auth/csrf' $null $null).Content | ConvertFrom-Json
Expect 'Incorrect password' (Status (Request POST '/api/auth/login' @{ email = $values.ADMIN_EMAIL; password = 'incorrect'; rememberMe = $false } $csrf.token)) 401
Expect 'Login' (Status (Request POST '/api/auth/login' $credentials $csrf.token)) 204
$me = Request GET '/api/auth/me' $null $null
Expect 'Authenticated session' (Status $me) 200
if ('SuperAdmin' -notin (($me.Content | ConvertFrom-Json).roles)) { throw 'Super administrator role missing from session' }
Expect 'Super administrator lists colleges' (Status (Request GET '/api/school/colleges' $null $null)) 200
Expect 'Super administrator denied college members' (Status (Request GET '/api/colleges' $null $null)) 403
Expect 'Super administrator denied business data' (Status (Request GET '/api/admin/courses' $null $null)) 403
Expect 'Super administrator denied old workspace' (Status (Request GET '/Admin/Home/Index' $null $null)) 403
$csrf = (Request GET '/api/auth/csrf' $null $null).Content | ConvertFrom-Json
Expect 'Logout' (Status (Request POST '/api/auth/logout' $null $csrf.token)) 204
Expect 'Session after logout' (Status (Request GET '/api/auth/me' $null $null)) 401
