// src/BankInfinity.Application/Common/Abstractions/IQuery.cs
using BankInfinity.Application.Common.Models;
using MediatR;

namespace BankInfinity.Application.Common.Abstractions;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;