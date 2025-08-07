build:
	cd NowPlaying && dotnet build

run: build
	cd NowPlaying && dotnet run --no-build
