import { defineConfig } from '@playwright/test';

const connection = process.env['UPLIFT_TEST_DB'];
if (
  !connection?.startsWith('Host=127.0.0.1;Port=') ||
  !connection.includes(';Database=uplift_test;')
)
  throw new Error('Run via test-db.sh');
const api = 'http://127.0.0.1:15245';
const baseURL = 'http://127.0.0.1:14200';
export default defineConfig({
  testDir: 'e2e',
  use: { baseURL, viewport: { width: 375, height: 760 } },
  webServer: [
    {
      command:
        'cd ../Uplift.API && dotnet ef database update --no-build && dotnet run --no-build --no-launch-profile',
      env: {
        ConnectionStrings__DefaultConnection: connection,
        ASPNETCORE_ENVIRONMENT: 'Development',
        ASPNETCORE_URLS: api,
      },
      url: api + '/api/debts',
      timeout: 120000,
    },
    {
      command: 'npm start -- --host 127.0.0.1 --port 14200',
      env: { UPLIFT_API: api },
      url: baseURL,
    },
  ],
});
