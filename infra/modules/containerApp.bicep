// infra/modules/containerApp.bicep
// One image serves the API and the Angular SPA, so the browser talks to a single origin and the
// SameSite=Strict auth cookies need no CORS. Quartz and the RabbitMQ consumers run in this process,
// which is why the app is pinned to exactly one replica.
@description('Container app name; also the first label of its public host name.')
param name string

param location string

param environmentId string

@description('User-assigned identity with AcrPull on the registry.')
param identityId string

param registryLoginServer string

@description('Application image, including its tag.')
param image string

@description('Public URL of this app; links in emails point here.')
param publicBaseUrl string

param rabbitMqHostName string

param rabbitMqUserName string

param smtpHost string

param smtpPort int

param bootstrapAdminFullName string

@secure()
param postgresConnectionString string

@secure()
param rabbitMqPassword string

@secure()
param jwtSigningKey string

@secure()
param groqApiKey string

@secure()
param smtpUsername string

@secure()
param smtpPassword string

@secure()
param cardsPanEncryptionKey string

@secure()
param cardsPanHashKey string

@secure()
param cardsCvvKey string

@secure()
param bootstrapAdminEmail string

@secure()
param bootstrapAdminPassword string

@secure()
param demoDataPassword string

var containerPort = 8080

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: name
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        transport: 'auto'
        targetPort: containerPort
        // Plain HTTP is redirected to HTTPS by the ingress, which also sets X-Forwarded-Proto.
        allowInsecure: false
      }
      registries: [
        {
          server: registryLoginServer
          identity: identityId
        }
      ]
      secrets: [
        {
          name: 'postgres-connection-string'
          value: postgresConnectionString
        }
        {
          name: 'rabbitmq-password'
          value: rabbitMqPassword
        }
        {
          name: 'jwt-signing-key'
          value: jwtSigningKey
        }
        {
          name: 'groq-api-key'
          value: groqApiKey
        }
        {
          name: 'smtp-username'
          value: smtpUsername
        }
        {
          name: 'smtp-password'
          value: smtpPassword
        }
        {
          name: 'cards-pan-encryption-key'
          value: cardsPanEncryptionKey
        }
        {
          name: 'cards-pan-hash-key'
          value: cardsPanHashKey
        }
        {
          name: 'cards-cvv-key'
          value: cardsCvvKey
        }
        {
          name: 'bootstrap-admin-email'
          value: bootstrapAdminEmail
        }
        {
          name: 'bootstrap-admin-password'
          value: bootstrapAdminPassword
        }
        {
          name: 'demo-data-password'
          value: demoDataPassword
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'bankinfinity'
          image: image
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            {
              name: 'ASPNETCORE_ENVIRONMENT'
              value: 'Production'
            }
            {
              name: 'ForwardedHeaders__ForwardLimit'
              value: '1'
            }
            {
              name: 'ConnectionStrings__Postgres'
              secretRef: 'postgres-connection-string'
            }
            {
              name: 'RabbitMq__HostName'
              value: rabbitMqHostName
            }
            {
              name: 'RabbitMq__Port'
              value: '5672'
            }
            {
              name: 'RabbitMq__UserName'
              value: rabbitMqUserName
            }
            {
              name: 'RabbitMq__Password'
              secretRef: 'rabbitmq-password'
            }
            {
              name: 'Jwt__SigningKey'
              secretRef: 'jwt-signing-key'
            }
            {
              name: 'Groq__ApiKey'
              secretRef: 'groq-api-key'
            }
            {
              name: 'Email__SmtpHost'
              value: smtpHost
            }
            {
              name: 'Email__SmtpPort'
              value: string(smtpPort)
            }
            {
              name: 'Email__Username'
              secretRef: 'smtp-username'
            }
            {
              name: 'Email__Password'
              secretRef: 'smtp-password'
            }
            {
              // Gmail sends only as the authenticated account, so the sender is the SMTP user.
              name: 'Email__FromAddress'
              secretRef: 'smtp-username'
            }
            {
              name: 'Frontend__BaseUrl'
              value: publicBaseUrl
            }
            {
              name: 'Cards__ActivePanKeyId'
              value: 'k1'
            }
            {
              name: 'Cards__PanEncryptionKeys__k1'
              secretRef: 'cards-pan-encryption-key'
            }
            {
              name: 'Cards__PanHashKey'
              secretRef: 'cards-pan-hash-key'
            }
            {
              name: 'Cards__CvvKey'
              secretRef: 'cards-cvv-key'
            }
            {
              name: 'Bootstrap__AdminEmail'
              secretRef: 'bootstrap-admin-email'
            }
            {
              name: 'Bootstrap__AdminPassword'
              secretRef: 'bootstrap-admin-password'
            }
            {
              name: 'Bootstrap__AdminFullName'
              value: bootstrapAdminFullName
            }
            {
              name: 'DemoData__Enabled'
              value: 'true'
            }
            {
              name: 'DemoData__Password'
              secretRef: 'demo-data-password'
            }
          ]
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/health/live'
                port: containerPort
              }
              initialDelaySeconds: 5
              periodSeconds: 10
              timeoutSeconds: 5
              failureThreshold: 3
            }
            {
              // Unhealthy until the schema exists and the admin bootstrap and demo seeding are done.
              type: 'Readiness'
              httpGet: {
                path: '/health/ready'
                port: containerPort
              }
              initialDelaySeconds: 5
              periodSeconds: 10
              timeoutSeconds: 5
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output fqdn string = app.properties.configuration.ingress.fqdn
