# CM-11 — Customer merge (golden record)

- MergeCustomersCommand: survivorship matrix + IBus.Publish(CustomerMerged)
- CustomerMergedSalesConsumer: Quotes, Orders, Contracts, children ParentCustomerId, relationships, tax, credit history
- Permission: Customer:Merge
- Never hard-delete loser

See artifacts/CM-11-Local-Apply.md for matrix and build-fix notes.
