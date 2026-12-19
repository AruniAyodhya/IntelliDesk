using IntelliDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task SeedAsync(AppDbContext db)
    {
        // Auto-apply any pending EF Core migrations on startup
        await db.Database.MigrateAsync();

        // Ensure AI_ANALYSES has separated analyst/requester draft columns on existing Oracle schemas
        await db.Database.ExecuteSqlRawAsync(@"
            DECLARE
                v_cnt NUMBER;
            BEGIN
                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'AnalystTroubleshootingSteps';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""AnalystTroubleshootingSteps"" NVARCHAR2(2000) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'RequesterReplyDraft';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""RequesterReplyDraft"" NVARCHAR2(2000) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'TICKETS' AND COLUMN_NAME = 'ClosedAt';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""TICKETS"" ADD (""ClosedAt"" TIMESTAMP(7) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'USERS' AND COLUMN_NAME = 'ProfilePictureUrl';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""USERS"" ADD (""ProfilePictureUrl"" NVARCHAR2(500) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'MaxSimilarity';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""MaxSimilarity"" DECIMAL(5,4) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'AbstentionTriggered';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""AbstentionTriggered"" NUMBER(1) DEFAULT 0 NOT NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'LowKbMatch';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""LowKbMatch"" NUMBER(1) DEFAULT 0 NOT NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'StrippedCitationsJson';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""StrippedCitationsJson"" NVARCHAR2(2000) NULL)';
                END IF;

                SELECT COUNT(*) INTO v_cnt FROM USER_TAB_COLUMNS
                WHERE TABLE_NAME = 'AI_ANALYSES' AND COLUMN_NAME = 'CitedArticlesJson';
                IF v_cnt = 0 THEN
                    EXECUTE IMMEDIATE 'ALTER TABLE ""AI_ANALYSES"" ADD (""CitedArticlesJson"" NCLOB NULL)';
                END IF;
            END;");

        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { RoleName = "Employee", Description = "Submit and track own tickets" },
                new Role { RoleName = "IT_Support", Description = "Triage, assign, and resolve tickets" },
                new Role { RoleName = "Admin", Description = "Manage users, categories, KB, and audits" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.TicketStatuses.AnyAsync())
        {
            db.TicketStatuses.AddRange(
                new TicketStatus { StatusName = "New", DisplayOrder = 1 },
                new TicketStatus { StatusName = "Triaged", DisplayOrder = 2 },
                new TicketStatus { StatusName = "Assigned", DisplayOrder = 3 },
                new TicketStatus { StatusName = "In Progress", DisplayOrder = 4 },
                new TicketStatus { StatusName = "Resolved", DisplayOrder = 5 },
                new TicketStatus { StatusName = "Closed", DisplayOrder = 6 }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Departments.AnyAsync())
        {
            db.Departments.AddRange(
                new Department { Name = "IT Service Desk", SupportEmail = "servicedesk@lds.lk" },
                new Department { Name = "Network & Infrastructure", SupportEmail = "network@lds.lk" },
                new Department { Name = "Business Applications", SupportEmail = "apps@lds.lk" },
                new Department { Name = "Sales & Warehouse Operations", SupportEmail = "ops@lds.lk" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Categories.AnyAsync())
        {
            var serviceDesk = await db.Departments.FirstAsync(d => d.Name == "IT Service Desk");
            var network = await db.Departments.FirstAsync(d => d.Name == "Network & Infrastructure");
            var apps = await db.Departments.FirstAsync(d => d.Name == "Business Applications");

            db.Categories.AddRange(
                new Category { Name = "Hardware & Laptops", DefaultDepartmentId = serviceDesk.DepartmentId },
                new Category { Name = "Password & Access", DefaultDepartmentId = serviceDesk.DepartmentId },
                new Category { Name = "Printers & Peripherals", DefaultDepartmentId = serviceDesk.DepartmentId },
                new Category { Name = "Email & Outlook", DefaultDepartmentId = apps.DepartmentId },
                new Category { Name = "Network & VPN", DefaultDepartmentId = network.DepartmentId },
                new Category { Name = "Business Systems", DefaultDepartmentId = apps.DepartmentId }
            );
            await db.SaveChangesAsync();
        }

        // Seed 3 demo users (Password for all: Password@123)
        if (!await db.Users.AnyAsync())
        {
            var adminRole = await db.Roles.FirstAsync(r => r.RoleName == "Admin");
            var supportRole = await db.Roles.FirstAsync(r => r.RoleName == "IT_Support");
            var empRole = await db.Roles.FirstAsync(r => r.RoleName == "Employee");
            var itDept = await db.Departments.FirstAsync(d => d.Name == "IT Service Desk");
            var opsDept = await db.Departments.FirstAsync(d => d.Name == "Sales & Warehouse Operations");

            db.Users.AddRange(
                new User
                {
                    EmployeeNo = "EMP-001",
                    FullName = "System Administrator",
                    Email = "admin@lds.lk",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password@123"),
                    RoleId = adminRole.RoleId,
                    DepartmentId = itDept.DepartmentId
                },
                new User
                {
                    EmployeeNo = "EMP-002",
                    FullName = "Kamal Perera (IT Support)",
                    Email = "support@lds.lk",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password@123"),
                    RoleId = supportRole.RoleId,
                    DepartmentId = itDept.DepartmentId
                },
                new User
                {
                    EmployeeNo = "EMP-003",
                    FullName = "Nimali Silva (Employee)",
                    Email = "employee@lds.lk",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password@123"),
                    RoleId = empRole.RoleId,
                    DepartmentId = opsDept.DepartmentId
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.KnowledgeArticles.AnyAsync())
        {
            var adminUser = await db.Users.FirstAsync(u => u.Email == "admin@lds.lk");
            var categories = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.CategoryId);
            var now = DateTime.UtcNow;

            var seedArticles = new (string Title, string Category, string Body)[]
            {
                ("Laptop Battery Draining Rapidly or Not Charging", "Hardware & Laptops",
                    "1. Verify the AC adapter LED is lit and securely connected to both the wall outlet and the laptop USB-C or barrel port. 2. Test with a known-working spare charger at the IT Service Desk if available. 3. Open Windows PowerShell and run 'powercfg /batteryreport' to check Full Charge Capacity vs Design Capacity. 4. If capacity is below 60% or the adapter fails to charge, log a hardware replacement request with your laptop asset tag."),
                ("Laptop Overheating or Loud Fan Noise During Work", "Hardware & Laptops",
                    "1. Place the laptop on a hard, flat desk surface; avoid soft surfaces that block bottom intake vents. 2. Open Task Manager (Ctrl+Shift+Esc) and sort by CPU to identify runaway background processes. 3. Save all open work and perform a full Windows Restart (not Shut Down) to clear stuck drivers. 4. If vents are visibly dusty or thermal throttling persists, bring the device to IT Service Desk for compressed-air cleaning and thermal inspection."),
                ("Lost, Stolen, or Physically Damaged Company Laptop Protocol", "Hardware & Laptops",
                    "1. Immediately report any lost or stolen LDS laptop to the IT Service Desk and Security within 1 hour so BitLocker keys and domain sessions can be revoked. 2. Do not attempt to repair cracked screens or liquid spills yourself; power off the device immediately and unplug all cables. 3. Provide the asset tag, location, and incident time in your ticket. 4. IT Support will issue a temporary loaner laptop after manager confirmation."),
                ("Resetting a Forgotten LDS Domain or Microsoft 365 Password", "Password & Access",
                    "1. Visit the LDS Self-Service Password Reset portal at https://passwordreset.microsoftonline.com using your @lds.lk email. 2. Verify your identity via the Microsoft Authenticator app or registered SMS number. 3. Choose a new password with at least 12 characters, including uppercase, lowercase, a digit, and a symbol, without reusing your last 5 passwords. 4. If your account is locked after 5 failed attempts, wait 15 minutes or contact IT Service Desk with your Employee ID."),
                ("Multi-Factor Authentication (MFA) Not Prompting on New Phone", "Password & Access",
                    "1. If you replaced or reset your mobile phone, your previous Authenticator registration will no longer receive push notifications. 2. Log a Password & Access ticket requesting an MFA re-registration reset, including your Employee No and manager's email for verification. 3. Once IT Support resets your MFA methods, sign in to https://aka.ms/mysecurityinfo on your laptop and scan the new QR code with Microsoft Authenticator."),
                ("Requesting Access to Shared Folders or Department Drives", "Password & Access",
                    "1. Confirm the exact network path (for example, \\\\lds-fs01\\Finance or \\\\lds-fs01\\Warehouse) and whether you need Read-Only or Read/Write access. 2. Obtain written approval from the folder owner or your department head. 3. Submit a ticket under Password & Access with the path and approval attached. 4. After IT Support adds you to the security group, sign out of Windows and sign back in for group permissions to take effect."),
                ("Clearing Print Queue Spooler Errors on Office Network Printers", "Printers & Peripherals",
                    "1. Check the printer LCD panel for paper jam, low toner, or offline warnings. 2. On Windows, open Services (services.msc), right-click 'Print Spooler', and select Restart. 3. Open Settings > Bluetooth & devices > Printers & scanners, select the LDS floor printer, and cancel all stuck documents. 4. Re-send a single test page; if the printer remains Offline across multiple PCs, report the printer asset ID to IT Service Desk."),
                ("Warehouse Thermal Barcode Label Printer Calibration and Alignment", "Printers & Peripherals",
                    "1. Verify the label roll and ribbon are loaded cleanly with the sensor centered under the label gap. 2. Hold the Feed button on the Zebra/TSC printer for 3 seconds until the status LED flashes twice to run auto-calibration. 3. Check that the printhead is clean using an isopropyl alcohol swab if barcodes scan poorly. 4. In the WMS print dialog, confirm the paper size matches 4x2 inch thermal labels."),
                ("External Monitor or USB-C Docking Station Not Detecting Display", "Printers & Peripherals",
                    "1. Confirm the docking station power brick is plugged in and the USB-C cable is connected to a Thunderbolt/DisplayPort-capable port on your laptop. 2. Press Windows + P and select 'Extend' to ensure display output is not set to 'PC screen only'. 3. Unplug the dock power for 30 seconds and reconnect to reset the display controller. 4. Test the HDMI/DisplayPort cable directly if the issue persists."),
                ("Outlook Stuck on 'Disconnected' or 'Trying to Connect' Status", "Email & Outlook",
                    "1. Verify your internet or VPN connection works by opening https://outlook.office.com in a browser. 2. In Outlook desktop, check the bottom-right status bar; if 'Work Offline' is enabled, click Send/Receive > Work Offline to disable it. 3. Close Outlook, press Windows + R, run 'outlook.exe /safe' to rule out faulty add-ins. 4. If prompted repeatedly for credentials, sign out and re-authenticate with your @lds.lk password and MFA."),
                ("Outlook Mailbox Quota Full or Unable to Send Large Attachments", "Email & Outlook",
                    "1. Check mailbox usage under File > Info > Cleanup Tools > Mailbox Cleanup. 2. Empty Deleted Items and Junk Email folders, and move older project emails to your Online Archive. 3. Note that LDS Exchange limits single email attachments to 25 MB; for larger files, upload to SharePoint/OneDrive and share a link instead. 4. Contact Business Applications if your mailbox remains over 95% after cleanup."),
                ("Adding a Shared Mailbox or Calendar in Microsoft Outlook", "Email & Outlook",
                    "1. Confirm you have been granted Full Access or Read permission to the shared mailbox (e.g., servicedesk@lds.lk or ops@lds.lk). 2. Shared mailboxes usually auto-map in Outlook within 60 minutes after permission is granted—restart Outlook to trigger sync. 3. To add manually: go to File > Account Settings > Account Settings > double-click your account > More Settings > Advanced > Add, and enter the shared email address."),
                ("LDS Corporate VPN Client Failing to Connect From Home or Field", "Network & VPN",
                    "1. Ensure your local Wi-Fi or mobile hotspot has active internet access before launching the VPN client. 2. Verify you are using your current @lds.lk domain password and approve the MFA push prompt within 30 seconds. 3. Disconnect and reconnect to your Wi-Fi, or switch DNS to automatic if captive portal login is blocking VPN ports. 4. If error 809 or TLS timeout persists, include a screenshot of the VPN log in your ticket for Network & Infrastructure."),
                ("Slow Wi-Fi or Frequent Disconnects at Head Office or Warehouse", "Network & VPN",
                    "1. Confirm you are connected to the corporate 'LDS-Corp' SSID rather than 'LDS-Guest'. 2. Toggle Wi-Fi off and on to roam to the nearest access point, especially when moving between warehouse bays. 3. Run 'ping 10.10.1.1 -n 10' in Command Prompt and note any packet loss or high latency (>50 ms). 4. Report your exact floor, bay number, and time of drop so Network & Infrastructure can inspect the access point."),
                ("Accessing Internal Intranet Sites When Connected via VPN", "Network & VPN",
                    "1. Confirm the VPN status shows 'Connected' and check that you received a 10.x.x.x virtual IP via 'ipconfig' in Command Prompt. 2. Clear browser DNS cache or test using an InPrivate/Incognito window. 3. Flush Windows DNS by running 'ipconfig /flushdns'. 4. If internal hostnames fail to resolve while IP addresses work, escalate to Network & Infrastructure with the output of 'nslookup'."),
                ("LDS ERP Sales Order Screen Freezing or Throwing Timeout Error", "Business Systems",
                    "1. Note the exact error code or screenshot and the Sales Order reference number you were editing. 2. Close extra browser tabs, clear cached site data for the ERP URL, and sign back in. 3. Check if colleagues in your warehouse or sales team experience the same slowdown to distinguish a local PC issue from a server bottleneck. 4. Do not re-submit payment or dispatch batches without checking Order History first; escalate to Business Applications."),
                ("Warehouse Management System (WMS) Handheld Scanner Sync Failure", "Business Systems",
                    "1. Verify the handheld scanner shows an active Wi-Fi icon on the warehouse SSID and battery is above 20%. 2. Tap 'Sync Queue' in the WMS app to retry pending stock movements manually. 3. Restart the WMS app from Android/Windows Settings > Force Stop, then reopen and sign in. 4. If stock counts remain stuck in 'Pending Upload', record the device ID and escalate to Business Applications immediately."),
                ("Exporting Monthly Sales Reports to CSV/Excel Fails in BI Portal", "Business Systems",
                    "1. Narrow the date range or branch filter—exports exceeding 50,000 rows may time out in the browser. 2. Use 'Schedule Background Export' instead of 'Instant Download' for full-quarter datasets. 3. Ensure pop-up blockers are disabled for the LDS BI portal domain. 4. If a scheduled report fails with 'Data Source Unavailable', log a ticket with the report name and filter parameters.")
            };

            foreach (var item in seedArticles)
            {
                db.KnowledgeArticles.Add(new KnowledgeArticle
                {
                    Title = item.Title,
                    Body = item.Body,
                    CategoryId = categories[item.Category],
                    Status = "Published",
                    AuthorId = adminUser.UserId,
                    ReviewedAt = now,
                    PublishedAt = now
                });
            }
            await db.SaveChangesAsync();
        }
    }
}