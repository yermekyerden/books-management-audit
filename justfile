export AWS_PROFILE := env_var_or_default("AWS_PROFILE", "sunrise-sprint")
export AWS_REGION := env_var_or_default("AWS_REGION", "ap-southeast-2")
export AWS_PAGER := ""

project := "src/BooksManagement.Audit"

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

# Build the Lambda deployment package
package:
    mkdir -p artifacts
    dotnet lambda package \
        --project-location {{ project }} \
        --configuration Release \
        --framework net10.0 \
        --function-architecture x86_64 \
        --output-package "{{ invocation_directory() }}/artifacts/audit.zip" \
        --disable-interactive true
