# Generates local development secrets and stores them with .NET User Secrets (never in appsettings.json).
# Run once from the repository root:  powershell -ExecutionPolicy Bypass -File .\setup-dev-secrets.ps1
$project = ".\src\LoanPortal.API"
$jwtKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$aesKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet user-secrets set "Jwt:SecretKey" $jwtKey --project $project
dotnet user-secrets set "DocumentStorage:EncryptionKey" $aesKey --project $project
Write-Host "Development secrets configured for $project" -ForegroundColor Green
