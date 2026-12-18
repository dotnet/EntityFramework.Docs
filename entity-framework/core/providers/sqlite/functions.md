---
title: Function Mappings - SQLite Database Provider - EF Core
description: Function Mappings of the SQLite EF Core database provider
author: SamMonoRT
ms.date: 12/17/2026
uid: core/providers/sqlite/functions
---
# Function Mappings of the SQLite EF Core Provider

This page shows which .NET members are translated into which SQL functions when using the SQLite provider.

## Aggregate functions

For general information about using aggregate functions in queries, see [Aggregate functions](xref:core/querying/complex-query-operators#aggregate-functions).

.NET                                                  | SQL                                | Added in
----------------------------------------------------- | ---------------------------------- | --------
group.Average(x => x.Property)                        | AVG(Property)
group.Average(x => x.DecimalProperty)                 | ef_avg(DecimalProperty)            | EF Core 9.0
group.Count()                                         | COUNT(*)
group.LongCount()                                     | COUNT(*)
group.Max(x => x.Property)                            | MAX(Property)
group.Max(x => x.DecimalProperty)                     | ef_max(DecimalProperty)            | EF Core 10.0
group.Max(x => x.TimeSpanProperty)                    | ef_timespan(MAX(ef_ticks(TimeSpanProperty))) | EF Core 12.0
group.Min(x => x.Property)                            | MIN(Property)
group.Min(x => x.DecimalProperty)                     | ef_min(DecimalProperty)            | EF Core 10.0
group.Min(x => x.TimeSpanProperty)                    | ef_timespan(MIN(ef_ticks(TimeSpanProperty))) | EF Core 12.0
group.Sum(x => x.Property)                            | SUM(Property)
group.Sum(x => x.DecimalProperty)                     | ef_sum(DecimalProperty)            | EF Core 9.0
string.Concat(group.Select(x => x.Property))          | group_concat(Property, '')
string.Concat(group.OrderBy(x => x.Other).Select(x => x.Property)) | group_concat(Property, '' ORDER BY Other) | EF Core 11.0
string.Join(separator, group.Select(x => x.Property)) | group_concat(Property, @separator)
string.Join(separator, group.OrderBy(x => x.Other).Select(x => x.Property)) | group_concat(Property, @separator ORDER BY Other) | EF Core 11.0

## Binary functions

.NET                                           | SQL                                  | Added in
---------------------------------------------- | ------------------------------------ | --------
bytes.Contains(value)                          | instr(@bytes, char(@value)) > 0
bytes.Length                                   | length(@bytes)
bytes.SequenceEqual(second)                    | @bytes = @second
EF.Functions.Hex(bytes)                        | hex(@bytes)
EF.Functions.Substr(bytes, startIndex)         | substr(@bytes, @startIndex)
EF.Functions.Substr(bytes, startIndex, length) | substr(@bytes, @startIndex, @length)
EF.Functions.Unhex(value)                      | unhex(@value)
EF.Functions.Unhex(value, ignoreChars)         | unhex(@value, @ignoreChars)

## Conversion functions

.NET                      | SQL
------------------------- | ---
boolValue.ToString()      | CASE WHEN @boolValue THEN 'True' ELSE 'False' END
byteValue.ToString()      | CAST(@byteValue AS TEXT)
bytes.ToString()          | CAST(@bytes AS TEXT)
charValue.ToString()      | CAST(@charValue AS TEXT)
dateTime.ToString()       | CAST(@dateTime AS TEXT)
dateTimeOffset.ToString() | CAST(@dateTimeOffset AS TEXT)
decimalValue.ToString()   | CAST(@decimalValue AS TEXT)
doubleValue.ToString()    | CAST(@doubleValue AS TEXT)
floatValue.ToString()     | CAST(@floatValue AS TEXT)
guid.ToString()           | CAST(@guid AS TEXT)
intValue.ToString()       | CAST(@intValue AS TEXT)
longValue.ToString()      | CAST(@longValue AS TEXT)
sbyteValue.ToString()     | CAST(@sbyteValue AS TEXT)
shortValue.ToString()     | CAST(@shortValue AS TEXT)
timeSpan.ToString()       | CAST(@timeSpan AS TEXT)
uintValue.ToString()      | CAST(@uintValue AS TEXT)
ushortValue.ToString()    | CAST(@ushortValue AS TEXT)

## Date and time functions

.NET                            | SQL                                                                      | Added in
------------------------------- | ------------------------------------------------------------------------ | --------
dateOnly.AddDays(value)         | date(@dateOnly, @value \|\| ' days')
dateOnly.AddMonths(months)      | date(@dateOnly, @months \|\| ' months')
dateOnly.AddYears(value)        | date(@dateOnly, @value \|\| ' years')
dateOnly.Day                    | strftime('%d', @dateOnly)
dateOnly.DayOfWeek              | strftime('%w', @dateOnly)
dateOnly.DayOfYear              | strftime('%j', @dateOnly)
DateOnly.FromDateTime(dateTime) | date(@dateTime)
dateOnly.Month                  | strftime('%m', @dateOnly)
dateOnly.Year                   | strftime('%Y', @dateOnly)
dateOnly.DayNumber              | CAST(julianday(@dateOnly) - julianday('0001-01-01') AS INTEGER)          | EF Core 10.0
DateTime.Now                    | datetime('now', 'localtime')
DateTime.Today                  | datetime('now', 'localtime', 'start of day')
DateTime.UtcNow                 | datetime('now')
dateTime.AddDays(value)         | datetime(@dateTime, @value \|\| ' days')
dateTime.AddHours(value)        | datetime(@dateTime, @value \|\| ' hours')
dateTime.AddMilliseconds(value) | datetime(@dateTime, (@value / 1000.0) \|\| ' seconds')
dateTime.AddMinutes(value)      | datetime(@dateTime, @value \|\| ' minutes')
dateTime.AddMonths(months)      | datetime(@dateTime, @months \|\| ' months')
dateTime.AddSeconds(value)      | datetime(@dateTime, @value \|\| ' seconds')
dateTime.AddTicks(value)        | datetime(@dateTime, (@value / 10000000.0) \|\| ' seconds')
dateTime.AddYears(value)        | datetime(@dateTime, @value \|\| ' years')
dateTime.Date                   | datetime(@dateTime, 'start of day')
dateTime.Day                    | strftime('%d', @dateTime)
dateTime.DayOfWeek              | strftime('%w', @dateTime)
dateTime.DayOfYear              | strftime('%j', @dateTime)
dateTime.Hour                   | strftime('%H', @dateTime)
dateTime.Millisecond            | (strftime('%f', @dateTime) * 1000) % 1000
dateTime.Minute                 | strftime('%M', @dateTime)
dateTime.Month                  | strftime('%m', @dateTime)
dateTime.Second                 | strftime('%S', @dateTime)
dateTime.Ticks                  | (julianday(@dateTime) - julianday('0001-01-01 00:00:00')) * 864000000000
dateTime.TimeOfDay              | time(@dateTime)
dateTime.Year                   | strftime('%Y', @dateTime)
[timeOnly.Hour](xref:System.TimeOnly.Hour)     | CAST(strftime('%H', @timeOnly) AS INTEGER)                    | EF Core 11.0
[timeOnly.Minute](xref:System.TimeOnly.Minute) | CAST(strftime('%M', @timeOnly) AS INTEGER)                    | EF Core 11.0
[timeOnly.Second](xref:System.TimeOnly.Second) | CAST(strftime('%S', @timeOnly) AS INTEGER)                    | EF Core 11.0

> [!NOTE]
> Some SQL has been simplified for illustration purposes. The actual SQL is more complex to handle a wider range of values.

## TimeSpan functions

`TimeSpan` values are stored as text, so these translations convert them to integer ticks (`ef_ticks`) and back (`ef_timespan`).

.NET                                  | SQL                                                                        | Added in
------------------------------------- | -------------------------------------------------------------------------- | --------
timeSpan.Ticks                        | ef_ticks(@timeSpan)                                                        | EF Core 12.0
timeSpan.Days                         | ef_ticks(@timeSpan) / 864000000000                                         | EF Core 12.0
timeSpan.Hours                        | (ef_ticks(@timeSpan) / 36000000000) % 24                                   | EF Core 12.0
timeSpan.Minutes                      | (ef_ticks(@timeSpan) / 600000000) % 60                                     | EF Core 12.0
timeSpan.Seconds                      | (ef_ticks(@timeSpan) / 10000000) % 60                                      | EF Core 12.0
timeSpan.Milliseconds                 | (ef_ticks(@timeSpan) / 10000) % 1000                                       | EF Core 12.0
timeSpan.TotalDays                    | CAST(ef_ticks(@timeSpan) AS REAL) / 864000000000.0                         | EF Core 12.0
timeSpan.TotalHours                   | CAST(ef_ticks(@timeSpan) AS REAL) / 36000000000.0                          | EF Core 12.0
timeSpan.TotalMinutes                 | CAST(ef_ticks(@timeSpan) AS REAL) / 600000000.0                            | EF Core 12.0
timeSpan.TotalSeconds                 | CAST(ef_ticks(@timeSpan) AS REAL) / 10000000.0                             | EF Core 12.0
timeSpan.TotalMilliseconds            | CAST(ef_ticks(@timeSpan) AS REAL) / 10000.0                                | EF Core 12.0
timeSpan.Duration()                   | ef_timespan(abs(ef_ticks(@timeSpan)))                                      | EF Core 12.0
timeSpan.Negate()                     | ef_timespan(-ef_ticks(@timeSpan))                                          | EF Core 12.0
-timeSpan                             | ef_timespan(-ef_ticks(@timeSpan))                                          | EF Core 12.0
timeSpan1 + timeSpan2                 | ef_timespan(ef_ticks(@timeSpan1) + ef_ticks(@timeSpan2))                   | EF Core 12.0
timeSpan1 - timeSpan2                 | ef_timespan(ef_ticks(@timeSpan1) - ef_ticks(@timeSpan2))                   | EF Core 12.0
timeSpan1 / timeSpan2                 | CAST(ef_ticks(@timeSpan1) AS REAL) / CAST(ef_ticks(@timeSpan2) AS REAL)   | EF Core 12.0
timeSpan * d                          | ef_timespan(CAST(ef_round(CAST(ef_ticks(@timeSpan) AS REAL) * @d) AS INTEGER)) | EF Core 12.0
timeSpan / d                          | ef_timespan(CAST(ef_round(CAST(ef_ticks(@timeSpan) AS REAL) / @d) AS INTEGER)) | EF Core 12.0
timeSpan1 < timeSpan2                 | ef_ticks(@timeSpan1) < ef_ticks(@timeSpan2)                                | EF Core 12.0
timeSpan1 <= timeSpan2                | ef_ticks(@timeSpan1) <= ef_ticks(@timeSpan2)                               | EF Core 12.0
timeSpan1 > timeSpan2                 | ef_ticks(@timeSpan1) > ef_ticks(@timeSpan2)                                | EF Core 12.0
timeSpan1 >= timeSpan2                | ef_ticks(@timeSpan1) >= ef_ticks(@timeSpan2)                               | EF Core 12.0

EF Core also translates `Microseconds`, `Nanoseconds`, `TotalMicroseconds`, and `TotalNanoseconds`.

> [!NOTE]
> Some SQL has been simplified for illustration purposes. The actual SQL is more complex to handle a wider range of values.

## Numeric functions

.NET                             | SQL                                  | Added in
-------------------------------- | ------------------------------------ | --------
-decimalValue                    | ef_negate(@decimalValue)
decimalValue - d                 | ef_add(@decimalValue, ef_negate(@d))
decimalValue * d                 | ef_multiply(@decimalValue, @d)
decimalValue / d                 | ef_divide(@decimalValue, @d)
decimalValue % d                 | ef_mod(@decimalValue, @d)
decimalValue + d                 | ef_add(@decimalValue, @d)
decimalValue < d                 | ef_compare(@decimalValue, @d) < 0
decimalValue <= d                | ef_compare(@decimalValue, @d) <= 0
decimalValue > d                 | ef_compare(@decimalValue, @d) > 0
decimalValue >= d                | ef_compare(@decimalValue, @d) >= 0
double.DegreesToRadians(degrees) | radians(@degrees)
double.RadiansToDegrees(radians) | degrees(@radians)
doubleValue % d                  | mod(@doubleValue, @d)
EF.Functions.Random()            | abs(random() / 9223372036854780000.0)
Math.Abs(value)                  | abs(@value)
Math.Acos(value)                 | acos(@value)
Math.Acosh(d)                    | acosh(@d)
Math.Asin(d)                     | asin(@d)
Math.Asinh(d)                    | asinh(@d)
Math.Atan(d)                     | atan(@d)
Math.Atan2(y, x)                 | atan2(@y, @x)
Math.Atanh(d)                    | atanh(@d)
Math.Ceiling(d)                  | ceiling(@d)
Math.Cos(d)                      | cos(@d)
Math.Cosh(value)                 | cosh(@value)
Math.Exp(d)                      | exp(@d)
Math.Floor(d)                    | floor(@d)
Math.Log(d)                      | ln(@d)                                | EF Core 8.0
Math.Log(a, newBase)             | log(@newBase, @a)                     | EF Core 8.0
Math.Log2(x)                     | log2(@x)                              | EF Core 8.0
Math.Log10(d)                    | log10(@d)                             | EF Core 8.0
Math.Max(val1, val2)             | max(@val1, @val2)
Math.Min(val1, val2)             | min(@val1, @val2)
Math.Pow(x, y)                   | pow(@x, @y)                           | EF Core 8.0
Math.Round(d)                    | round(@d)
Math.Round(d, digits)            | round(@d, @digits)
Math.Sign(d)                     | sign(@d)                              | EF Core 8.0
Math.Sin(a)                      | sin(@a)                               | EF Core 8.0
Math.Sinh(value)                 | sinh(@value)                          | EF Core 8.0
Math.Sqrt(d)                     | sqrt(@d)                              | EF Core 8.0
Math.Tan(a)                      | tan(@a)                               | EF Core 8.0
Math.Tanh(value)                 | tanh(@value)                          | EF Core 8.0
Math.Truncate(d)                 | trunc(@d)                             | EF Core 8.0

> [!TIP]
> In addition to the methods listed here, corresponding [generic math](/dotnet/standard/generics/math) implementations
> and <xref:System.MathF> methods are also translated. For example, `Math.Sin`, `MathF.Sin`, `double.Sin`,
> and `float.Sin` all map to the `sin` function in SQL.

> [!TIP]
> SQL functions prefixed with `ef_` are created by EF Core.

## String functions

.NET                                                         | SQL
------------------------------------------------------------ | ---
char.ToLower(c)                                              | lower(@c)
char.ToUpper(c)                                              | upper(@c)
EF.Functions.Collate(operand, collation)                     | @operand COLLATE @collation
EF.Functions.Glob(matchExpression, pattern)                  | @matchExpression GLOB @pattern
EF.Functions.Like(matchExpression, pattern)                  | @matchExpression LIKE @pattern
EF.Functions.Like(matchExpression, pattern, escapeCharacter) | @matchExpression LIKE @pattern ESCAPE @escapeCharacter
Regex.IsMatch(input, pattern)                                | @input REGEXP @pattern
string.Compare(strA, strB)                                   | CASE WHEN @strA = @strB THEN 0 ... END
string.Concat(str0, str1)                                    | @str0 \|\| @str1
string.IsNullOrEmpty(value)                                  | @value IS NULL OR @value = ''
string.IsNullOrWhiteSpace(value)                             | @value IS NULL OR trim(@value) = ''
stringValue.CompareTo(strB)                                  | CASE WHEN @stringValue = @strB THEN 0 ... END
stringValue.Contains(value)                                  | instr(@stringValue, @value) > 0
stringValue.EndsWith(value)                                  | @stringValue LIKE '%' \|\| @value
stringValue.FirstOrDefault()                                 | substr(@stringValue, 1, 1)
stringValue.IndexOf(value)                                   | instr(@stringValue, @value) - 1
stringValue.LastOrDefault()                                  | substr(@stringValue, length(@stringValue), 1)
stringValue.Length                                           | length(@stringValue)
stringValue.Replace(oldValue, newValue)                      | replace(@stringValue, @oldValue, @newValue)
stringValue.StartsWith(value)                                | @stringValue LIKE @value \|\| '%'
stringValue.Substring(startIndex)                            | substr(@stringValue, @startIndex + 1)
stringValue.Substring(startIndex, length)                    | substr(@stringValue, @startIndex + 1, @length)
stringValue.ToLower()                                        | lower(@stringValue)
stringValue.ToUpper()                                        | upper(@stringValue)
stringValue.Trim()                                           | trim(@stringValue)
stringValue.Trim(trimChar)                                   | trim(@stringValue, @trimChar)
stringValue.TrimEnd()                                        | rtrim(@stringValue)
stringValue.TrimEnd(trimChar)                                | rtrim(@stringValue, @trimChar)
stringValue.TrimStart()                                      | ltrim(@stringValue)
stringValue.TrimStart(trimChar)                              | ltrim(@stringValue, @trimChar)

> [!NOTE]
> Some SQL has been simplified for illustration purposes. The actual SQL is more complex to handle a wider range of values.

## Miscellaneous functions

.NET                                     | SQL
---------------------------------------- | ---
collection.Contains(item)                | @item IN @collection
enumValue.HasFlag(flag)                  | @enumValue & @flag = @flag
nullable.GetValueOrDefault()             | coalesce(@nullable, 0)
nullable.GetValueOrDefault(defaultValue) | coalesce(@nullable, @defaultValue)

## See also

* [Spatial Function Mappings](xref:core/providers/sqlite/spatial#spatial-function-mappings)
