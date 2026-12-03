# Fix duplicate AddBundleToQuote after CS0841/CS0128

A correct `AddBundleToQuoteCommand` + handler lives in:

`Application/Commands/AddBundleToQuoteCommand.cs`

**Required:** remove the old block from `SalesCommands.cs` so you do not get CS0111 duplicate type errors.

Delete from (and including):

```csharp
public sealed record AddBundleToQuoteCommand(
```

through the closing brace of `AddBundleToQuoteHandler` (ends just before the next top-level type or EOF if it was last).

Typically that was ~lines 1531–1669 in the broken version.

After delete, rebuild — errors CS0841 / CS0128 / CS0136 / CS0103 for parent/child should be gone.
