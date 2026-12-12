-- Bước 6 (NoSQL): bảng outbox đồng bộ SQL Server -> Elasticsearch. IDEMPOTENT: chạy lại nhiều lần an toàn.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

USE [HotelNoSQL_QuanLyKhachSan];
GO

IF OBJECT_ID(N'dbo.SearchOutbox', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[SearchOutbox] (
        [Id]          bigint        NOT NULL IDENTITY(1,1),
        [EntityType]  varchar(20)   NOT NULL,                       -- GUEST | ROOMTYPE
        [EntityId]    varchar(20)   NOT NULL,                       -- MaKhach / MaLoai
        [Operation]   varchar(10)   NOT NULL,                       -- UPSERT | DELETE
        [CreatedAt]   datetime2     NOT NULL CONSTRAINT [DF_SearchOutbox_CreatedAt] DEFAULT (SYSDATETIME()),
        [ProcessedAt] datetime2     NULL,
        [Attempts]    int           NOT NULL CONSTRAINT [DF_SearchOutbox_Attempts] DEFAULT (0),
        [LastError]   nvarchar(500) NULL,
        CONSTRAINT [PK_SearchOutbox] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SearchOutbox_EntityType] CHECK ([EntityType] IN ('GUEST', 'ROOMTYPE')),
        CONSTRAINT [CK_SearchOutbox_Operation] CHECK ([Operation] IN ('UPSERT', 'DELETE'))
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SearchOutbox_ChuaXuLy' AND object_id = OBJECT_ID(N'dbo.SearchOutbox'))
    CREATE INDEX [IX_SearchOutbox_ChuaXuLy] ON [dbo].[SearchOutbox] ([Id]) WHERE [ProcessedAt] IS NULL;
GO
