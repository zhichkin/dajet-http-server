
DECLARE @boolean  boolean = TRUE
DECLARE @integer  integer    = 100
DECLARE @big_int  integer(8) = 333
DECLARE @int32_to_int64 integer(8) = 333
DECLARE @decimal      decimal  = 123.00
DECLARE @int32_to_dec decimal  = 321
DECLARE @int64_to_dec decimal  = 9876543210
DECLARE @datetime     datetime = '2026-08-01 12:34:56'
DECLARE @string       string = 'Это строка'
DECLARE @str_date     string = '2027-01-01 12:34:56'
DECLARE @str_uuid     string = '11111111-2222-3333-4444-555555555555'
DECLARE @str_entity   string = '{111:11111111-2222-3333-4444-555555555555}'
DECLARE @binary       binary = 0xDEADBEEF
DECLARE @uuid         uuid   = '11111111-2222-3333-4444-555555555555'
DECLARE @entity       entity = {111:11111111-2222-3333-4444-555555555555}

--DECLARE @union_error    union = '11111111-2222-3333-4444-555555555555'
--DECLARE @union_array    array(union) = []
DECLARE @union_default  union
DECLARE @union_boolean  union = TRUE
DECLARE @union_decimal  union = 1.00
DECLARE @union_integer  union = 1
DECLARE @union_datetime union(datetime,decimal) = '2026-08-01 00:00:00'
DECLARE @union_string   union = 'Union string'
DECLARE @union_entity   union(entity,boolean) = {111:11111111-2222-3333-4444-555555555555}

--DECLARE @array_empty  array  = []
DECLARE @array_string array(string) = ['aaa','bbb','ccc']

-- TODO: JSON не поддерживает int64
-- DECLARE @str_bin   binary = '0xDEADBEEF'
-- DECLARE @str_int64 integer(8) = '9876543210'

--PRINT 'boolean = ' + @boolean

PRIVATE @result object

SET @result.union_default  = JSON(@union_default)
SET @result.union_boolean  = JSON(@union_boolean)
SET @result.union_decimal  = JSON(@union_decimal)
SET @result.union_integer  = JSON(@union_integer)
SET @result.union_datetime = JSON(@union_datetime)
SET @result.union_string   = JSON(@union_string)
SET @result.union_entity   = JSON(@union_entity)

RETURN @result