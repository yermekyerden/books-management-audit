export AWS_PROFILE := env_var_or_default("AWS_PROFILE", "sunrise-sprint")
export AWS_REGION := env_var_or_default("AWS_REGION", "ap-southeast-2")
export AWS_PAGER := ""

default:
    @just --list

# Restore dependencies and local tools
restore:
    dotnet restore
    dotnet tool restore

# Build the solution
build:
    dotnet build

# Run automated tests
test:
    dotnet test

# Format the codebase
format:
    dotnet csharpier format .

# Verify code formatting
format-check:
    dotnet csharpier check .

# Audit NuGet dependencies
audit:
    dotnet list package --vulnerable --include-transitive

# Clean build artifacts
clean:
    dotnet clean

# Authenticate with AWS
login:
    aws login

# Build one Lambda deployment package
package component="audit":
    #!/usr/bin/env bash
    set -euo pipefail

    component="{{ component }}"

    case "$component" in
        audit) project="src/BooksManagement.Audit" ;;
        publisher) project="src/BooksManagement.Audit.Publisher" ;;
        *) echo "Unknown component: $component" >&2; exit 1 ;;
    esac

    mkdir -p artifacts

    dotnet lambda package \
        --project-location "$project" \
        --configuration Release \
        --framework net10.0 \
        --function-architecture x86_64 \
        --msbuild-parameters "/p:RestoreLockedMode=true" \
        --output-package "$PWD/artifacts/$component.zip" \
        --disable-interactive true

# Build both Lambda packages
package-all: (package "audit") (package "publisher")

# Verify the solution using locked dependencies
check:
    dotnet restore --locked-mode
    dotnet csharpier check .
    dotnet build --no-restore
    dotnet test --no-build
