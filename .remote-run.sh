code=0
dotnet test sim/Game.Sim.Tests -nologo 2>&1 | tail -60 || code=1
dotnet test shared/Game.Config.Tests -nologo 2>&1 | tail -60
dotnet test tools/balance/Game.Balance.Tests -nologo 2>&1 | tail -60
dotnet run --project tools/validator 2>&1 | tail
