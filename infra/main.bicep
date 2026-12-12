// infra/main.bicep
// Everything lives in one resource group, created and deleted on demand. A deployment runs in two
// phases: deployApp=false creates or updates everything except the application, the migrate job
// then brings the schema up to date, and deployApp=true rolls out the application on that schema.
targetScope = 'resourceGroup'

@description('Azure region for every resource. No default: the subscription policy decides which regions are allowed.')
param location string

@description('Tag of the app and migrator images in the registry (the commit SHA).')
param imageTag string

@description('False for the first phase of a deployment: everything except the bankinfinity container app.')
param deployApp bool = true

param smtpHost string = 'smtp.gmail.com'

param smtpPort int = 587

param bootstrapAdminFullName string = 'BankInfinity Administrator'

@secure()
param postgresAdminPassword string

@secure()
param jwtSigningKey string

@secure()
param rabbitMqPassword string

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

var suffix = uniqueString(resourceGroup().id)
var appName = 'bankinfinity'
var rabbitMqName = 'rabbitmq'
var rabbitMqUserName = 'bankinfinity'
var postgresAdminLogin = 'bankinfinity'
var databaseName = 'bankinfinity'

module logAnalytics 'modules/logAnalytics.bicep' = {
  name: 'logAnalytics'
  params: {
    name: 'log-bi-${suffix}'
    location: location
  }
}

module environment 'modules/containerAppsEnvironment.bicep' = {
  name: 'containerAppsEnvironment'
  params: {
    name: 'cae-bi-${suffix}'
    location: location
    logAnalyticsWorkspaceName: logAnalytics.outputs.name
  }
}

module registry 'modules/containerRegistry.bicep' = {
  name: 'containerRegistry'
  params: {
    location: location
  }
}

module identity 'modules/managedIdentity.bicep' = {
  name: 'managedIdentity'
  params: {
    name: 'id-bi-${suffix}'
    location: location
    registryName: registry.outputs.name
  }
}

module postgres 'modules/postgres.bicep' = {
  name: 'postgres'
  params: {
    name: 'psql-bi-${suffix}'
    location: location
    administratorLogin: postgresAdminLogin
    administratorPassword: postgresAdminPassword
    databaseName: databaseName
  }
}

module rabbitMq 'modules/rabbitMq.bicep' = {
  name: 'rabbitMq'
  params: {
    name: rabbitMqName
    location: location
    environmentId: environment.outputs.id
    userName: rabbitMqUserName
    password: rabbitMqPassword
  }
}

var postgresConnectionString = 'Host=${postgres.outputs.fullyQualifiedDomainName};Port=5432;Database=${postgres.outputs.databaseName};Username=${postgresAdminLogin};Password=${postgresAdminPassword};SSL Mode=Require'

// The app's public host name is its name under the environment's domain, known before the app exists.
var appUrl = 'https://${appName}.${environment.outputs.defaultDomain}'

module migrateJob 'modules/migrateJob.bicep' = {
  name: 'migrateJob'
  params: {
    name: 'migrate'
    location: location
    environmentId: environment.outputs.id
    identityId: identity.outputs.id
    registryLoginServer: registry.outputs.loginServer
    image: '${registry.outputs.loginServer}/bankinfinity-migrator:${imageTag}'
    postgresConnectionString: postgresConnectionString
  }
}

module app 'modules/containerApp.bicep' = if (deployApp) {
  name: 'containerApp'
  params: {
    name: appName
    location: location
    environmentId: environment.outputs.id
    identityId: identity.outputs.id
    registryLoginServer: registry.outputs.loginServer
    image: '${registry.outputs.loginServer}/bankinfinity:${imageTag}'
    publicBaseUrl: appUrl
    rabbitMqHostName: rabbitMq.outputs.name
    rabbitMqUserName: rabbitMqUserName
    smtpHost: smtpHost
    smtpPort: smtpPort
    bootstrapAdminFullName: bootstrapAdminFullName
    postgresConnectionString: postgresConnectionString
    rabbitMqPassword: rabbitMqPassword
    jwtSigningKey: jwtSigningKey
    groqApiKey: groqApiKey
    smtpUsername: smtpUsername
    smtpPassword: smtpPassword
    cardsPanEncryptionKey: cardsPanEncryptionKey
    cardsPanHashKey: cardsPanHashKey
    cardsCvvKey: cardsCvvKey
    bootstrapAdminEmail: bootstrapAdminEmail
    bootstrapAdminPassword: bootstrapAdminPassword
    demoDataPassword: demoDataPassword
  }
}

output appUrl string = appUrl

output migrateJobName string = migrateJob.outputs.name
