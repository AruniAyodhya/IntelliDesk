using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IntelliDesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DEPARTMENTS",
                columns: table => new
                {
                    DepartmentId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Name = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SupportEmail = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: true),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DEPARTMENTS", x => x.DepartmentId);
                });

            migrationBuilder.CreateTable(
                name: "ROLES",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    RoleName = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLES", x => x.RoleId);
                });

            migrationBuilder.CreateTable(
                name: "TICKET_STATUS",
                columns: table => new
                {
                    StatusId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    StatusName = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    DisplayOrder = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TICKET_STATUS", x => x.StatusId);
                });

            migrationBuilder.CreateTable(
                name: "CATEGORIES",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Name = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    DefaultDepartmentId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CATEGORIES", x => x.CategoryId);
                    table.ForeignKey(
                        name: "FK_CATEGORIES_DEPARTMENTS_DefaultDepartmentId",
                        column: x => x.DefaultDepartmentId,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    EmployeeNo = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    FullName = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: false),
                    PasswordHash = table.Column<string>(type: "NVARCHAR2(255)", maxLength: 255, nullable: false),
                    RoleId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DepartmentId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_USERS_DEPARTMENTS_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USERS_ROLES_RoleId",
                        column: x => x.RoleId,
                        principalTable: "ROLES",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AUDIT_LOGS",
                columns: table => new
                {
                    AuditId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    UserId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Action = table.Column<string>(type: "NVARCHAR2(80)", maxLength: 80, nullable: false),
                    EntityType = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    Details = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    IpAddress = table.Column<string>(type: "NVARCHAR2(45)", maxLength: 45, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_LOGS", x => x.AuditId);
                    table.ForeignKey(
                        name: "FK_AUDIT_LOGS_USERS_UserId",
                        column: x => x.UserId,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KNOWLEDGE_ARTICLES",
                columns: table => new
                {
                    ArticleId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Title = table.Column<string>(type: "NVARCHAR2(250)", maxLength: 250, nullable: false),
                    Body = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    CategoryId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    AuthorId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KNOWLEDGE_ARTICLES", x => x.ArticleId);
                    table.ForeignKey(
                        name: "FK_KNOWLEDGE_ARTICLES_CATEGORIES_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "CATEGORIES",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KNOWLEDGE_ARTICLES_USERS_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TICKETS",
                columns: table => new
                {
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TicketRef = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    RequesterId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AssignedTo = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CategoryId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    StatusId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Priority = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Impact = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TICKETS", x => x.TicketId);
                    table.ForeignKey(
                        name: "FK_TICKETS_CATEGORIES_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "CATEGORIES",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TICKETS_TICKET_STATUS_StatusId",
                        column: x => x.StatusId,
                        principalTable: "TICKET_STATUS",
                        principalColumn: "StatusId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TICKETS_USERS_AssignedTo",
                        column: x => x.AssignedTo,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TICKETS_USERS_RequesterId",
                        column: x => x.RequesterId,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AI_ANALYSES",
                columns: table => new
                {
                    AnalysisId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    ModelVersion = table.Column<string>(type: "NVARCHAR2(80)", maxLength: 80, nullable: false),
                    PredictedCategoryId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PredictedPriority = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: true),
                    RecommendedDepartmentId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Confidence = table.Column<decimal>(type: "DECIMAL(5,4)", precision: 5, scale: 4, nullable: false),
                    Rationale = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    SuggestedDraft = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    ReviewStatus = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ReviewedBy = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AI_ANALYSES", x => x.AnalysisId);
                    table.ForeignKey(
                        name: "FK_AI_ANALYSES_CATEGORIES_PredictedCategoryId",
                        column: x => x.PredictedCategoryId,
                        principalTable: "CATEGORIES",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AI_ANALYSES_DEPARTMENTS_RecommendedDepartmentId",
                        column: x => x.RecommendedDepartmentId,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AI_ANALYSES_TICKETS_TicketId",
                        column: x => x.TicketId,
                        principalTable: "TICKETS",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AI_ANALYSES_USERS_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ATTACHMENTS",
                columns: table => new
                {
                    AttachmentId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    UploadedBy = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FileName = table.Column<string>(type: "NVARCHAR2(255)", maxLength: 255, nullable: false),
                    StorageKey = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    MimeType = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ATTACHMENTS", x => x.AttachmentId);
                    table.ForeignKey(
                        name: "FK_ATTACHMENTS_TICKETS_TicketId",
                        column: x => x.TicketId,
                        principalTable: "TICKETS",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ATTACHMENTS_USERS_UploadedBy",
                        column: x => x.UploadedBy,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NOTIFICATIONS",
                columns: table => new
                {
                    NotificationId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    UserId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    Type = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    IsRead = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NOTIFICATIONS", x => x.NotificationId);
                    table.ForeignKey(
                        name: "FK_NOTIFICATIONS_TICKETS_TicketId",
                        column: x => x.TicketId,
                        principalTable: "TICKETS",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_NOTIFICATIONS_USERS_UserId",
                        column: x => x.UserId,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TICKET_COMMENTS",
                columns: table => new
                {
                    CommentId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    AuthorId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Body = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    IsInternal = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TICKET_COMMENTS", x => x.CommentId);
                    table.ForeignKey(
                        name: "FK_TICKET_COMMENTS_TICKETS_TicketId",
                        column: x => x.TicketId,
                        principalTable: "TICKETS",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TICKET_COMMENTS_USERS_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TICKET_HISTORY",
                columns: table => new
                {
                    HistoryId = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TicketId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    ChangedBy = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FieldName = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    OldValue = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: true),
                    NewValue = table.Column<string>(type: "NCLOB", maxLength: 4000, nullable: true),
                    ChangedAt = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TICKET_HISTORY", x => x.HistoryId);
                    table.ForeignKey(
                        name: "FK_TICKET_HISTORY_TICKETS_TicketId",
                        column: x => x.TicketId,
                        principalTable: "TICKETS",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TICKET_HISTORY_USERS_ChangedBy",
                        column: x => x.ChangedBy,
                        principalTable: "USERS",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AI_ANALYSIS_SOURCES",
                columns: table => new
                {
                    AnalysisId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    ArticleId = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    RetrievalRank = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SimilarityScore = table.Column<decimal>(type: "DECIMAL(6,5)", precision: 6, scale: 5, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AI_ANALYSIS_SOURCES", x => new { x.AnalysisId, x.ArticleId });
                    table.ForeignKey(
                        name: "FK_AI_ANALYSIS_SOURCES_AI_ANALYSES_AnalysisId",
                        column: x => x.AnalysisId,
                        principalTable: "AI_ANALYSES",
                        principalColumn: "AnalysisId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AI_ANALYSIS_SOURCES_KNOWLEDGE_ARTICLES_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "KNOWLEDGE_ARTICLES",
                        principalColumn: "ArticleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSES_PredictedCategoryId",
                table: "AI_ANALYSES",
                column: "PredictedCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSES_RecommendedDepartmentId",
                table: "AI_ANALYSES",
                column: "RecommendedDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSES_ReviewedBy",
                table: "AI_ANALYSES",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSES_TicketId",
                table: "AI_ANALYSES",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_AI_ANALYSIS_SOURCES_ArticleId",
                table: "AI_ANALYSIS_SOURCES",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_ATTACHMENTS_TicketId",
                table: "ATTACHMENTS",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_ATTACHMENTS_UploadedBy",
                table: "ATTACHMENTS",
                column: "UploadedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_EntityType_EntityId_CreatedAt",
                table: "AUDIT_LOGS",
                columns: new[] { "EntityType", "EntityId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_LOGS_UserId",
                table: "AUDIT_LOGS",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_CATEGORIES_DefaultDepartmentId",
                table: "CATEGORIES",
                column: "DefaultDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_CATEGORIES_Name",
                table: "CATEGORIES",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_Name",
                table: "DEPARTMENTS",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KNOWLEDGE_ARTICLES_AuthorId",
                table: "KNOWLEDGE_ARTICLES",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_KNOWLEDGE_ARTICLES_CategoryId",
                table: "KNOWLEDGE_ARTICLES",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATIONS_TicketId",
                table: "NOTIFICATIONS",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_NOTIFICATIONS_UserId_IsRead_CreatedAt",
                table: "NOTIFICATIONS",
                columns: new[] { "UserId", "IsRead", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_RoleName",
                table: "ROLES",
                column: "RoleName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TICKET_COMMENTS_AuthorId",
                table: "TICKET_COMMENTS",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_TICKET_COMMENTS_TicketId_CreatedAt",
                table: "TICKET_COMMENTS",
                columns: new[] { "TicketId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TICKET_HISTORY_ChangedBy",
                table: "TICKET_HISTORY",
                column: "ChangedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TICKET_HISTORY_TicketId_ChangedAt",
                table: "TICKET_HISTORY",
                columns: new[] { "TicketId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TICKET_STATUS_StatusName",
                table: "TICKET_STATUS",
                column: "StatusName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TICKETS_AssignedTo_StatusId",
                table: "TICKETS",
                columns: new[] { "AssignedTo", "StatusId" });

            migrationBuilder.CreateIndex(
                name: "IX_TICKETS_CategoryId",
                table: "TICKETS",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TICKETS_RequesterId",
                table: "TICKETS",
                column: "RequesterId");

            migrationBuilder.CreateIndex(
                name: "IX_TICKETS_StatusId_Priority_CreatedAt",
                table: "TICKETS",
                columns: new[] { "StatusId", "Priority", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TICKETS_TicketRef",
                table: "TICKETS",
                column: "TicketRef",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERS_DepartmentId",
                table: "USERS",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_Email",
                table: "USERS",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERS_EmployeeNo",
                table: "USERS",
                column: "EmployeeNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERS_RoleId",
                table: "USERS",
                column: "RoleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AI_ANALYSIS_SOURCES");

            migrationBuilder.DropTable(
                name: "ATTACHMENTS");

            migrationBuilder.DropTable(
                name: "AUDIT_LOGS");

            migrationBuilder.DropTable(
                name: "NOTIFICATIONS");

            migrationBuilder.DropTable(
                name: "TICKET_COMMENTS");

            migrationBuilder.DropTable(
                name: "TICKET_HISTORY");

            migrationBuilder.DropTable(
                name: "AI_ANALYSES");

            migrationBuilder.DropTable(
                name: "KNOWLEDGE_ARTICLES");

            migrationBuilder.DropTable(
                name: "TICKETS");

            migrationBuilder.DropTable(
                name: "CATEGORIES");

            migrationBuilder.DropTable(
                name: "TICKET_STATUS");

            migrationBuilder.DropTable(
                name: "USERS");

            migrationBuilder.DropTable(
                name: "DEPARTMENTS");

            migrationBuilder.DropTable(
                name: "ROLES");
        }
    }
}
