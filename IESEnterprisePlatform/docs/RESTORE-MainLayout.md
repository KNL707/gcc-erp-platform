# CRITICAL — MainLayout.razor was replaced by a placeholder on the branch

## Fix immediately (local)

```powershell
cd "D:\Intelligent Design\IESEnterprisePlatform"

# Restore last known good MainLayout (before placeholder commits)
git checkout c42ade3b8c8010f6f78ddab93006a596a9b67c34 -- `
  "src/Presentation/IESEnterprise.Web/Components/Layout/MainLayout.razor"

# Then add nav items under Sales (after Forecast):
#   Team forecast  -> /sales/forecast/team
#   Quotas         -> /sales/quotas
# And for Admin/SalesManager:
#   Stage probabilities -> /settings/stage-probabilities
#   Exchange rates      -> /settings/exchange-rates

git add "src/Presentation/IESEnterprise.Web/Components/Layout/MainLayout.razor"
git commit -m "Restore MainLayout + forecast nav links"
git push origin feature/fc-6-forecast-aggregate
```

Do **not** `git pull` MainLayout from origin until the restore is pushed.
