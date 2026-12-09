// src/auth/LoginPage.tsx
// The sign-in screen shown to unauthenticated users.

import { useEffect, useState } from 'react'
import { useForm } from 'react-hook-form'
import QRCode from 'qrcode'
import {
    useBeginAuthenticatorSetup,
    useLogin,
    useVerifyAuthenticator
} from '../core/hooks/useAuth'

interface LoginFields { accountName: string; password: string }

export default function LoginPage() {
    return (
        <div className="login-page">
            <div className="login-card animate-fade-in">
                {/* Logo */}
                <div className="login-logo">
                    <div className="login-logo-icon">🏪</div>
                    <h1 className="login-title">Small Business Manager</h1>
                    <p className="login-subtitle">Manage your business with ease</p>
                </div>

                <LoginForm />
                <p className="login-registration-note">
                    Public account registration is disabled.
                </p>
            </div>
        </div>
    )
}
// ---------------------------------------------------------------------------
// Login form
// ---------------------------------------------------------------------------
function LoginForm() {
    const login = useLogin()
    const [challenge, setChallenge] = useState<{ token: string; setupRequired: boolean } | null>(null)
    const { register, handleSubmit, formState: { errors } } = useForm<LoginFields>()

    const onSubmit = (data: LoginFields) => login.mutate(data, {
        onSuccess: (result) => {
            if (result.requiresAuthenticator) {
                setChallenge({
                    token: result.challengeToken,
                    setupRequired: result.requiresAuthenticatorSetup
                })
            }
        }
    })

    if (challenge) {
        return (
            <AuthenticatorStep
                challengeToken={challenge.token}
                setupRequired={challenge.setupRequired}
                onCancel={() => setChallenge(null)}
            />
        )
    }

    return (
        <form className="login-form" id="login-form" onSubmit={handleSubmit(onSubmit)} noValidate>
            {login.error && (
                <div className="alert alert-error">
                    <span>🔒</span>
                    <span>Invalid email/username or password. Please try again.</span>
                </div>
            )}

            <div className="form-group">
                <label className="form-label" htmlFor="login-account-name">Email or username</label>
                <input
                    id="login-account-name"
                    type="text"
                    className={`form-input ${errors.accountName ? 'error' : ''}`}
                    placeholder="Your email or username"
                    autoComplete="username"
                    {...register('accountName', { required: 'Email or username is required' })}
                />
                {errors.accountName && <span className="form-error">{errors.accountName.message}</span>}
            </div>

            <div className="form-group">
                <label className="form-label" htmlFor="login-password">Password</label>
                <input
                    id="login-password"
                    type="password"
                    className={`form-input ${errors.password ? 'error' : ''}`}
                    placeholder="Your password"
                    autoComplete="current-password"
                    {...register('password', { required: 'Password is required' })}
                />
                {errors.password && <span className="form-error">{errors.password.message}</span>}
            </div>

            <button
                id="login-submit"
                type="submit"
                className="btn btn-primary btn-lg"
                disabled={login.isPending}
            >
                {login.isPending ? <span className="spinner" /> : 'Sign In'}
            </button>
        </form>
    )
}

function AuthenticatorStep({
    challengeToken,
    setupRequired,
    onCancel
}: {
    challengeToken: string
    setupRequired: boolean
    onCancel: () => void
}) {
    const setup = useBeginAuthenticatorSetup()
    const verify = useVerifyAuthenticator()
    const { register, handleSubmit, formState: { errors } } = useForm<{ code: string }>()
    const [qrCodeDataUrl, setQrCodeDataUrl] = useState<string | null>(null)
    const [qrCodeError, setQrCodeError] = useState(false)

    useEffect(() => {
        let isCurrent = true
        setQrCodeDataUrl(null)
        setQrCodeError(false)

        if (setup.data?.otpauthUri) {
            QRCode.toDataURL(setup.data.otpauthUri, {
                errorCorrectionLevel: 'M',
                margin: 2,
                width: 220
            }).then(
                (dataUrl) => {
                    if (isCurrent) setQrCodeDataUrl(dataUrl)
                },
                () => {
                    if (isCurrent) setQrCodeError(true)
                }
            )
        }

        return () => {
            isCurrent = false
        }
    }, [setup.data?.otpauthUri])

    const onSubmit = ({ code }: { code: string }) =>
        verify.mutate({ challengeToken, code })

    return (
        <form className="login-form" onSubmit={handleSubmit(onSubmit)} noValidate>
            <h2>{setupRequired ? 'Set up Google Authenticator' : 'Two-factor authentication'}</h2>
            {setupRequired && (
                <div className="form-group">
                    {setup.isPending && <p>Preparing your authenticator setup...</p>}
                    {setup.error && (
                        <div className="alert alert-error">
                            Authenticator setup could not be started. Try again or sign in again.
                        </div>
                    )}
                    {!setup.data && (
                        <button
                            type="button"
                            className="btn btn-primary"
                            onClick={() => setup.mutate(challengeToken)}
                            disabled={setup.isPending}
                        >
                            {setup.isPending ? <span className="spinner" /> : 'Prepare authenticator'}
                        </button>
                    )}
                    {setup.data && (
                        <>
                            <p>Scan this QR code with Google Authenticator, or enter the setup key manually.</p>
                            {qrCodeDataUrl && (
                                <img
                                    src={qrCodeDataUrl}
                                    alt="QR code to set up Google Authenticator"
                                    width={220}
                                    height={220}
                                    style={{ display: 'block', margin: '0 auto var(--space-4)' }}
                                />
                            )}
                            {qrCodeError && (
                                <div className="alert alert-error">
                                    Could not generate the QR code. Use the setup key below instead.
                                </div>
                            )}
                            <label className="form-label" htmlFor="authenticator-secret">Setup key</label>
                            <input
                                id="authenticator-secret"
                                className="form-input"
                                value={setup.data.secret}
                                readOnly
                                onFocus={(event) => event.currentTarget.select()}
                            />
                        </>
                    )}
                </div>
            )}
            {!setupRequired && <p>Enter the 6-digit code from Google Authenticator.</p>}

            <div className="form-group">
                <label className="form-label" htmlFor="authenticator-code">Authenticator code</label>
                <input
                    id="authenticator-code"
                    type="text"
                    inputMode="numeric"
                    autoComplete="one-time-code"
                    maxLength={6}
                    className={`form-input ${errors.code ? 'error' : ''}`}
                    {...register('code', {
                        required: 'Enter the 6-digit code',
                        pattern: { value: /^\d{6}$/, message: 'The code must contain 6 digits' }
                    })}
                />
                {errors.code && <span className="form-error">{errors.code.message}</span>}
            </div>
            {verify.error && (
                <div className="alert alert-error">
                    The code is invalid or expired. Check Google Authenticator and try again.
                </div>
            )}
            <button
                type="submit"
                className="btn btn-primary btn-lg"
                disabled={verify.isPending || (setupRequired && !setup.data)}
            >
                {verify.isPending ? <span className="spinner" /> : 'Verify and sign in'}
            </button>
            <button type="button" className="btn btn-lg" onClick={onCancel}>
                Back to sign in
            </button>
        </form>
    )
}
