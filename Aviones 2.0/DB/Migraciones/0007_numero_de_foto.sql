-- Migración 7: el número de foto de cada material. Las fotos se guardan como archivos numerados
-- (cada una con su número, sin repetir); el número se carga en el material y se ve en el listado.

SET NOCOUNT ON;

ALTER TABLE dbo.Materiales ADD FotoNumero NVARCHAR(50) NULL;
GO
