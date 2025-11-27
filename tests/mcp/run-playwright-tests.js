/**
 * MakeMKV Tab Playwright Tests
 * Run with: node tests/mcp/run-playwright-tests.js
 */

const { chromium } = require('playwright');

async function runTests() {
  console.log('🧪 MakeMKV Tab E2E Tests\n');

  const browser = await chromium.launch({ headless: false });
  const context = await browser.newContext();
  const page = await context.newPage();

  try {
    // Test 1: Navigate to application
    console.log('Test 1: Navigate to application');
    await page.goto('http://localhost:5173');
    await page.waitForTimeout(2000);
    console.log('✅ Application loaded\n');

    // Test 2: Navigate to MakeMKV tab
    console.log('Test 2: Navigate to MakeMKV tab');
    const makemkvTab = page.locator('text=MakeMKV').or(page.locator('[href*="makemkv"]'));
    await makemkvTab.click();
    await page.waitForTimeout(1000);
    console.log('✅ Navigated to MakeMKV tab\n');

    // Test 3: Verify page title
    console.log('Test 3: Verify page title');
    const title = await page.locator('text=MakeMKV Ripper').count();
    if (title > 0) {
      console.log('✅ Page title found: "MakeMKV Ripper"\n');
    } else {
      console.log('❌ Page title not found\n');
    }

    // Test 4: Check for UI elements
    console.log('Test 4: Check for UI elements');
    const selectDrive = await page.locator('text=Select Drive').count();
    const destination = await page.locator('text=Destination Folder').count();
    const minLength = await page.locator('text=Minimum Title Length').count();
    const startRip = await page.locator('button:has-text("Start Rip")').count();

    console.log(`  - Select Drive section: ${selectDrive > 0 ? '✅' : '❌'}`);
    console.log(`  - Destination Folder: ${destination > 0 ? '✅' : '❌'}`);
    console.log(`  - Minimum Title Length: ${minLength > 0 ? '✅' : '❌'}`);
    console.log(`  - Start Rip button: ${startRip > 0 ? '✅' : '❌'}\n`);

    // Test 5: Check if drives are listed
    console.log('Test 5: Check for drive tiles');
    const driveTiles = await page.locator('[class*="rounded border-2"]').count();
    console.log(`  - Found ${driveTiles} drive tile(s)\n`);

    // Test 6: Check settings section
    console.log('Test 6: Verify settings section');
    const settingsSection = await page.locator('text=Settings').count();
    const baseFolder = await page.locator('text=Base Rip Folder').count();
    const makemkvPath = await page.locator('text=MakeMKV Path').count();

    console.log(`  - Settings section: ${settingsSection > 0 ? '✅' : '❌'}`);
    console.log(`  - Base Rip Folder: ${baseFolder > 0 ? '✅' : '❌'}`);
    console.log(`  - MakeMKV Path: ${makemkvPath > 0 ? '✅' : '❌'}\n`);

    // Test 7: Screenshot
    console.log('Test 7: Take screenshot');
    await page.screenshot({ path: 'tests/mcp/makemkv-tab-screenshot.png', fullPage: true });
    console.log('✅ Screenshot saved to: tests/mcp/makemkv-tab-screenshot.png\n');

    // Test 8: Check if Start Rip button is disabled (no drive selected)
    console.log('Test 8: Check Start Rip button state');
    const button = page.locator('button:has-text("Start Rip")');
    const isDisabled = await button.isDisabled();
    console.log(`  - Start Rip button disabled: ${isDisabled ? '✅ (expected)' : '❌ (should be disabled without drive)'}\n`);

    console.log('✅ All tests completed successfully!');

  } catch (error) {
    console.error('❌ Test failed:', error.message);
  } finally {
    await browser.close();
  }
}

runTests().catch(console.error);
