-- FC-2 AddPipelineForecastColumns (run against sales DB if not using EF scaffold)
IF COL_LENGTH('sales.SalesPipelineEntries', 'Currency') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD Currency nvarchar(3) NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'ExpectedCloseDate') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD ExpectedCloseDate datetimeoffset NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'OwnerUserId') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD OwnerUserId uniqueidentifier NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'OwnerName') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD OwnerName nvarchar(200) NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'ClosedAt') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD ClosedAt datetimeoffset NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'ValueAtClose') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD ValueAtClose decimal(18,2) NULL;
IF COL_LENGTH('sales.SalesPipelineEntries', 'CurrencyAtClose') IS NULL
    ALTER TABLE sales.SalesPipelineEntries ADD CurrencyAtClose nvarchar(3) NULL;
