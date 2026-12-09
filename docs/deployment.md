# Deployment Guide

## Prerequisites

| Requirement | Version | Notes |
|-------------|---------|-------|
| .NET Runtime | 10.0 | ASP.NET Core 10 Preview |
| SQL Server | 2022 | Developer/Express/Standard/Enterprise |
| SMTP Server | - | Gmail, SendGrid, Mailgun, Azure Communication Services, etc. |
| OS | Windows Server 2022+ / Linux (Ubuntu 22.04+) | For IIS or Kestrel |

## Configuration Reference

### Required Environment Variables

```bash
# Database
ConnectionStrings__DefaultConnection="Server=your-sql-server;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;Encrypt=True"

# Email (SMTP)
Email__Smtp__Host="smtp.sendgrid.net"
Email__Smtp__Port="587"
Email__Smtp__Username="apikey"
Email__Smtp__AppPassword="SG.your-api-key"
Email__Smtp__FromAddress="noreply@yourdomain.com"
Email__Smtp__FromName="ClubEventWeb"
Email__Smtp__UseStartTls="true"

# Security
Bootstrap__SetupKey="your-secure-random-setup-key-min-32-chars"
ASPNETCORE_ENVIRONMENT="Production"

# Optional: Serilog
Serilog__MinimumLevel__Default="Information"
Serilog__WriteTo__File__path="logs/clubevent-.txt"
Serilog__WriteTo__File__rollingInterval="Day"
Serilog__WriteTo__File__retainedFileCountLimit="30"
```

### User Secrets (Development Only)

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True"
dotnet user-secrets set "Email:Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Email:Smtp:Port" "587"
dotnet user-secrets set "Email:Smtp:Username" "your-email@gmail.com"
dotnet user-secrets set "Email:Smtp:AppPassword" "your-16-char-app-password"
dotnet user-secrets set "Email:Smtp:FromAddress" "your-email@gmail.com"
dotnet user-secrets set "Email:Smtp:FromName" "ClubEventWeb Dev"
dotnet user-secrets set "Email:Smtp:UseStartTls" "true"
dotnet user-secrets set "Bootstrap:SetupKey" "dev-setup-key-change-in-prod"
```

## Docker Deployment

### Single Container (with external SQL Server)

```dockerfile
# Build
docker build -t clubeventweb:latest .

# Run
docker run -d \
  --name clubeventweb \
  -p 8080:8080 \
  -p 8081:8081 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection="Server=host.docker.internal;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True" \
  -e Email__Smtp__Host="smtp.sendgrid.net" \
  -e Email__Smtp__Port="587" \
  -e Email__Smtp__Username="apikey" \
  -e Email__Smtp__AppPassword="SG.xxx" \
  -e Email__Smtp__FromAddress="noreply@yourdomain.com" \
  -e Email__Smtp__FromName="ClubEventWeb" \
  -e Email__Smtp__UseStartTls="true" \
  -e Bootstrap__SetupKey="your-secure-setup-key" \
  -v clubevent-logs:/app/logs \
  -v clubevent-uploads:/app/wwwroot/uploads \
  --restart unless-stopped \
  clubeventweb:latest
```

### Docker Compose (Full Stack)

```yaml
# docker-compose.prod.yml
services:
  web:
    image: ghcr.io/your-org/clubeventweb:latest
    container_name: clubeventweb
    ports:
      - "80:8080"
      - "443:8081"
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
      - ASPNETCORE_URLS=http://+:8080;https://+:8081
      - ConnectionStrings__DefaultConnection=Server=db;Database=ClubEventDb;User=sa;Password=${DB_PASSWORD};TrustServerCertificate=True
      - Email__Smtp__Host=${SMTP_HOST}
      - Email__Smtp__Port=${SMTP_PORT}
      - Email__Smtp__Username=${SMTP_USERNAME}
      - Email__Smtp__AppPassword=${SMTP_PASSWORD}
      - Email__Smtp__FromAddress=${SMTP_FROM_ADDRESS}
      - Email__Smtp__FromName=ClubEventWeb
      - Email__Smtp__UseStartTls=true
      - Bootstrap__SetupKey=${SETUP_KEY}
    volumes:
      - clubevent-logs:/app/logs
      - clubevent-uploads:/app/wwwroot/uploads
      - ./certs:/https:ro
    depends_on:
      db:
        condition: service_healthy
    restart: unless-stopped
    healthcheck:
      test: ["CMD", "curl", "-f", "http://localhost:8080/health"]
      interval: 30s
      timeout: 10s
      retries: 3
      start_period: 20s

  db:
    image: mcr.microsoft.com/mssql/server:2022-latest
    container_name: clubeventdb
    environment:
      - ACCEPT_EULA=Y
      - SA_PASSWORD=${DB_PASSWORD}
      - MSSQL_PID=Developer
    volumes:
      - sql_data:/var/opt/mssql
      - ./backups:/backups
    healthcheck:
      test: ["CMD-SHELL", "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P ${DB_PASSWORD} -C -Q 'SELECT 1' || exit 1"]
      interval: 10s
      timeout: 5s
      retries: 10
      start_period: 30s
    restart: unless-stopped

  nginx:
    image: nginx:alpine
    ports:
      - "80:80"
      - "443:443"
    volumes:
      - ./nginx.conf:/etc/nginx/nginx.conf:ro
      - ./certs:/etc/nginx/certs:ro
    depends_on:
      - web
    restart: unless-stopped

volumes:
  sql_data:
  clubevent-logs:
  clubevent-uploads:
```

```bash
# Create .env file with production values
cat > .env << EOF
DB_PASSWORD=YourStrong@Passw0rd
SMTP_HOST=smtp.sendgrid.net
SMTP_PORT=587
SMTP_USERNAME=apikey
SMTP_PASSWORD=SG.your-api-key
SMTP_FROM_ADDRESS=noreply@yourdomain.com
SETUP_KEY=your-very-secure-random-setup-key-at-least-32-characters-long
EOF

# Deploy
docker-compose -f docker-compose.prod.yml up -d
```

### SSL/TLS with Docker

```nginx
# nginx.conf
events {
    worker_connections 1024;
}

http {
    upstream clubeventweb {
        server web:8080;
    }

    server {
        listen 80;
        server_name yourdomain.com;
        return 301 https://$server_name$request_uri;
    }

    server {
        listen 443 ssl http2;
        server_name yourdomain.com;

        ssl_certificate /etc/nginx/certs/fullchain.pem;
        ssl_certificate_key /etc/nginx/certs/privkey.pem;
        ssl_protocols TLSv1.2 TLSv1.3;
        ssl_ciphers HIGH:!aNULL:!MD5;

        location / {
            proxy_pass http://clubeventweb;
            proxy_set_header Host $host;
            proxy_set_header X-Real-IP $remote_addr;
            proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
            proxy_set_header X-Forwarded-Proto $scheme;
            proxy_cache_bypass $http_upgrade;
            
            # WebSocket support for future SignalR
            proxy_http_version 1.1;
            proxy_set_header Upgrade $http_upgrade;
            proxy_set_header Connection "upgrade";
        }
    }
}
```

## Azure App Service Deployment

### 1. Create Resources

```bash
# Resource group
az group create --name rg-clubeventweb --location eastus

# SQL Server
az sql server create \
  --name sql-clubeventweb \
  --resource-group rg-clubeventweb \
  --location eastus \
  --admin-user sqladmin \
  --admin-password "YourStrong@Passw0rd"

# SQL Database
az sql db create \
  --resource-group rg-clubeventweb \
  --server sql-clubeventweb \
  --name ClubEventDb \
  --service-objective S0

# App Service Plan
az appservice plan create \
  --name asp-clubeventweb \
  --resource-group rg-clubeventweb \
  --location eastus \
  --sku P1v3 \
  --is-linux

# Web App
az webapp create \
  --resource-group rg-clubeventweb \
  --plan asp-clubeventweb \
  --name clubeventweb \
  --runtime "DOTNET|10.0" \
  --deployment-container-image-name ghcr.io/your-org/clubeventweb:latest
```

### 2. Configure Application Settings

```bash
az webapp config appsettings set \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --settings \
    ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS="http://+:8080" \
    ConnectionStrings__DefaultConnection="Server=tcp:sql-clubeventweb.database.windows.net,1433;Initial Catalog=ClubEventDb;Persist Security Info=False;User ID=sqladmin;Password=YourStrong@Passw0rd;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;" \
    Email__Smtp__Host="smtp.sendgrid.net" \
    Email__Smtp__Port="587" \
    Email__Smtp__Username="apikey" \
    Email__Smtp__AppPassword="SG.your-api-key" \
    Email__Smtp__FromAddress="noreply@yourdomain.com" \
    Email__Smtp__FromName="ClubEventWeb" \
    Email__Smtp__UseStartTls="true" \
    Bootstrap__SetupKey="your-secure-setup-key"
```

### 3. Configure Health Checks

```bash
# Enable health check path
az webapp config set \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --generic-configurations '{"healthCheckPath": "/health/ready"}'
```

### 4. Enable HTTPS Only & TLS 1.2

```bash
az webapp config set \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --https-only true \
  --min-tls-version 1.2
```

### 5. Custom Domain & SSL

```bash
# Map custom domain
az webapp config hostname add \
  --resource-group rg-clubeventweb \
  --webapp-name clubeventweb \
  --hostname yourdomain.com

# Upload SSL certificate (PFX)
az webapp config ssl upload \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --certificate-file ./cert.pfx \
  --certificate-password "cert-password"

# Bind SSL
az webapp config ssl bind \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --certificate-thumbprint <THUMBPRINT> \
  --ssl-type SNI
```

## IIS Deployment (Windows Server)

### 1. Install Prerequisites

```powershell
# Install .NET 10 Hosting Bundle
# Download from https://dotnet.microsoft.com/download/dotnet/10.0

# Install IIS with ASP.NET Core Module
Install-WindowsFeature Web-Server, Web-Asp-Net45, NET-Framework-45-ASPNET, Web-Mgmt-Console, WAS-Process-Model
```

### 2. Publish Application

```bash
dotnet publish ClubEventWeb/ClubEventWeb.csproj -c Release -o C:\inetpub\ClubEventWeb
```

### 3. Configure Application Pool

```powershell
# Create App Pool
New-WebAppPool -Name "ClubEventWeb" -Force
Set-ItemProperty IIS:\AppPools\ClubEventWeb -Name "managedRuntimeVersion" -Value ""
Set-ItemProperty IIS:\AppPools\ClubEventWeb -Name "managedPipelineMode" -Value "Integrated"
Set-ItemProperty IIS:\AppPools\ClubEventWeb -Name "processModel.identityType" -Value "ApplicationPoolIdentity"
```

### 4. Create Website

```powershell
# Create website
New-Website -Name "ClubEventWeb" -Port 80 -PhysicalPath "C:\inetpub\ClubEventWeb" -ApplicationPool "ClubEventWeb"

# Configure SSL binding (requires cert in cert store)
# Get cert thumbprint from certlm.msc
$cert = Get-ChildItem Cert:\LocalMachine\My | Where-Object {$_.Subject -like "*yourdomain.com*"}
New-WebBinding -Name "ClubEventWeb" -IP "*" -Port 443 -Protocol https
$binding = Get-WebBinding -Name "ClubEventWeb" -Protocol https
$binding.AddSslCertificate($cert.GetCertHashString(), "My")
```

### 5. Configure Environment Variables

Create `C:\inetpub\ClubEventWeb\web.config` with environment variables or use `appsettings.Production.json`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <location path="." inheritInChildApplications="false">
    <system.webServer>
      <handlers>
        <add name="aspNetCore" path="*" verb="*" modules="AspNetCoreModuleV2" resourceType="Unspecified" />
      </handlers>
      <aspNetCore processPath="dotnet" arguments="ClubEventWeb.dll" stdoutLogEnabled="true" stdoutLogFile=".\logs\stdout" hostingModel="inprocess">
        <environmentVariables>
          <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
          <environmentVariable name="ConnectionStrings__DefaultConnection" value="Server=localhost;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True" />
          <environmentVariable name="Email__Smtp__Host" value="smtp.sendgrid.net" />
          <environmentVariable name="Email__Smtp__Port" value="587" />
          <environmentVariable name="Email__Smtp__Username" value="apikey" />
          <environmentVariable name="Email__Smtp__AppPassword" value="SG.your-api-key" />
          <environmentVariable name="Email__Smtp__FromAddress" value="noreply@yourdomain.com" />
          <environmentVariable name="Email__Smtp__FromName" value="ClubEventWeb" />
          <environmentVariable name="Email__Smtp__UseStartTls" value="true" />
          <environmentVariable name="Bootstrap__SetupKey" value="your-secure-setup-key" />
        </environmentVariables>
      </aspNetCore>
    </system.webServer>
  </location>
</configuration>
```

## Database Migration Strategy

### Initial Deployment

```bash
# Run migrations on target database
dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context ClubEventDbContext --connection "YourConnectionString"
dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context AuthDbContext --connection "YourConnectionString"
```

### Zero-Downtime Migrations

1. **Backward-Compatible Migrations Only**
   - Add columns as nullable or with defaults
   - Never drop columns in same deployment
   - Use multi-phase deployments for breaking changes

2. **Migration Process**
   ```bash
   # 1. Deploy new code (backward-compatible)
   # 2. Run migrations
   dotnet ef database update --context ClubEventDbContext
   dotnet ef database update --context AuthDbContext
   
   # 3. Verify health
   curl https://yourdomain.com/health/ready
   
   # 4. Complete deployment
   ```

3. **Rollback Plan**
   - Keep previous Docker image tagged
   - `docker-compose up -d --force-recreate` with previous tag
   - EF Core migrations are reversible: `dotnet ef database update PreviousMigration`

## Monitoring & Alerting

### Health Check Endpoints

| Endpoint | Use For | Expected Response |
|----------|---------|-------------------|
| `/health` | Liveness (k8s/container) | 200 OK, "Healthy" |
| `/health/ready` | Readiness (traffic routing) | 200 OK if DB + Email config OK |
| `/health-ui` | Human debugging | HTML dashboard |

### Recommended Alerts

```yaml
# Prometheus alerts example
groups:
- name: clubeventweb
  rules:
  - alert: HealthCheckFailing
    expr: probe_success{job="clubeventweb",endpoint="/health/ready"} == 0
    for: 2m
    labels:
      severity: critical
    annotations:
      summary: "ClubEventWeb health check failing"
      
  - alert: HighErrorRate
    expr: rate(http_requests_total{status=~"5.."}[5m]) > 0.05
    for: 5m
    labels:
      severity: warning
    annotations:
      summary: "High 5xx error rate"
      
  - alert: DatabaseConnectionPoolExhausted
    expr: sql_connection_pool_used / sql_connection_pool_max > 0.9
    for: 5m
    labels:
      severity: warning
    annotations:
      summary: "SQL connection pool near exhaustion"
      
  - alert: EmailSendFailures
    expr: increase(email_send_failures_total[15m]) > 5
    for: 5m
    labels:
      severity: warning
    annotations:
      summary: "Multiple email send failures"
```

### Log Aggregation

Configure Serilog to ship logs to:
- **Seq**: `WriteTo.Seq("https://seq.yourdomain.com", apiKey: "...")`
- **Elasticsearch**: `WriteTo.Elasticsearch(...)`
- **Azure Monitor**: `WriteTo.AzureAnalytics(...)`
- **Datadog**: `WriteTo.DatadogLogs(...)`

## Backup & Disaster Recovery

### Database Backups

```bash
# Automated backup script (run via cron/Azure Automation)
#!/bin/bash
DATE=$(date +%Y%m%d_%H%M%S)
BACKUP_FILE="clubeventdb_${DATE}.bak"

# SQL Server backup
/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C \
  -Q "BACKUP DATABASE ClubEventDb TO DISK = '/var/opt/mssql/backup/${BACKUP_FILE}' WITH COMPRESSION, CHECKSUM"

# Upload to blob storage
az storage blob upload \
  --account-name yourstorageaccount \
  --container-name backups \
  --file "/var/opt/mssql/backup/${BACKUP_FILE}" \
  --name "sql/${BACKUP_FILE}"

# Cleanup old local backups (keep 7 days)
find /var/opt/mssql/backup -name "*.bak" -mtime +7 -delete
```

### Uploads Backup

```bash
# Sync wwwroot/uploads to blob storage
az storage blob sync \
  --account-name yourstorageaccount \
  --container-name uploads \
  --source /app/wwwroot/uploads \
  --destination uploads/
```

### Restore Procedure

```bash
# 1. Restore database
/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$SA_PASSWORD" -C \
  -Q "RESTORE DATABASE ClubEventDb FROM DISK = '/var/opt/mssql/backup/clubeventdb_20240115_030000.bak' WITH REPLACE, RECOVERY"

# 2. Verify schema version
dotnet ef migrations list --context ClubEventDbContext --connection "YourConnectionString"

# 3. Run any pending migrations
dotnet ef database update --context ClubEventDbContext --connection "YourConnectionString"

# 4. Restore uploads
az storage blob sync \
  --account-name yourstorageaccount \
  --container-name uploads \
  --source uploads/ \
  --destination /app/wwwroot/uploads
```

## Security Hardening Checklist

- [ ] Change default `Bootstrap:SetupKey` after initial admin creation
- [ ] Use strong SQL passwords (25+ chars, special characters)
- [ ] Use SMTP app passwords, not account passwords
- [ ] Enable SQL Server encryption (Force Encryption = Yes)
- [ ] Restrict SQL Server firewall to app server IPs only
- [ ] Enable HSTS (already configured in Program.cs)
- [ ] Configure CSP headers if needed
- [ ] Regular security scans (Trivy in CI, dependabot)
- [ ] Rotate secrets quarterly
- [ ] Audit admin users quarterly
- [ ] Enable Azure Defender / Microsoft Defender for Cloud if on Azure

## Performance Tuning

### SQL Server

```sql
-- Recommended indexes (EF Core creates most)
CREATE INDEX IX_Attendees_EventId_IsCancelled_IsWaitlisted 
ON Attendees (EventId) INCLUDE (IsCancelled, IsWaitlisted, RegistrationDate);

CREATE INDEX IX_ClubPosts_CreatedAt_Id 
ON ClubPosts (CreatedAt DESC, Id DESC);

-- Connection pooling (in connection string)
;Pooling=true;Min Pool Size=5;Max Pool Size=100;Connection Timeout=30
```

### ASP.NET Core

```csharp
// In Program.cs - already configured
builder.Services.AddDbContext<ClubEventDbContext>(options =>
    options.UseSqlServer(connectionString, sql => 
    {
        sql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
        sql.CommandTimeout(30);
    }));
```

### Caching (Future Enhancement)

```csharp
// Add distributed cache for multi-instance
builder.Services.AddStackExchangeRedisCache(options => 
{
    options.Configuration = "redis:6379";
});

// Response caching for public endpoints
builder.Services.AddResponseCaching();
app.UseResponseCaching();
```

## Rollback Procedures

### Docker Rollback

```bash
# List available tags
docker images ghcr.io/your-org/clubeventweb --format "{{.Tag}}"

# Rollback to previous version
docker-compose -f docker-compose.prod.yml pull ghcr.io/your-org/clubeventweb:v1.2.3
docker-compose -f docker-compose.prod.yml up -d web
```

### Azure App Service Rollback

```bash
# List deployment slots
az webapp deployment slot list --resource-group rg-clubeventweb --name clubeventweb

# Swap to previous slot
az webapp deployment slot swap \
  --resource-group rg-clubeventweb \
  --name clubeventweb \
  --slot previous \
  --target-slot production
```

### Database Rollback

```bash
# If migration was applied but needs rollback
dotnet ef database update PreviousMigrationName --context ClubEventDbContext --connection "YourConnectionString"
dotnet ef database update PreviousMigrationName --context AuthDbContext --connection "YourConnectionString"
```