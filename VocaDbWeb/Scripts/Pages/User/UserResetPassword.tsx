import Button from '@/Bootstrap/Button';
import { Layout } from '@/Components/Shared/Layout';
import { ValidationSummaryPanel } from '@/Components/Shared/Partials/Shared/ValidationSummaryPanel';
import { showErrorMessage, showSuccessMessage } from '@/Components/ui';
import { userRepo } from '@/Repositories/UserRepository';
import { UserResetPasswordStore } from '@/Stores/User/UserResetPasswordStore';
import { useVdb } from '@/VdbContext';
import { getReasonPhrase } from 'http-status-codes';
import { runInAction } from 'mobx';
import { observer } from 'mobx-react-lite';
import React from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate, useParams } from 'react-router-dom';

interface UserResetPasswordLayoutProps {
	userResetPasswordStore: UserResetPasswordStore;
}

const UserResetPasswordLayout = observer(
	({
		userResetPasswordStore,
	}: UserResetPasswordLayoutProps): React.ReactElement => {
		const vdb = useVdb();

		const { t, ready } = useTranslation(['ViewRes', 'ViewRes.User']);

		const title = t('ViewRes.User:ResetPassword.ResetPassword');

		const navigate = useNavigate();

		React.useEffect(() => {
			userResetPasswordStore.checkRequest();
		}, [userResetPasswordStore]);

		return (
			<Layout pageTitle={title} ready={ready} title={title}>
				{userResetPasswordStore.requestValid === false ? (
					<p>
						{t('ViewRes.User:ResetPassword.InvalidRequest')}{' '}
						<Link to="/User/ForgotPassword">
							{t('ViewRes.User:ResetPassword.RequestNewLink')}
						</Link>
					</p>
				) : (
					<>
						{userResetPasswordStore.errors && (
							<ValidationSummaryPanel
								message={t('ViewRes.User:ResetPassword.UnableToProcessRequest')}
								errors={userResetPasswordStore.errors}
							/>
						)}

						<form
							onSubmit={async (e): Promise<void> => {
								e.preventDefault();

								if (
									userResetPasswordStore.newPass !==
									userResetPasswordStore.newPassAgain
								) {
									runInAction(() => {
										userResetPasswordStore.errors = {
											newPassAgain: [
												t('ViewRes.User:MySettings.PasswordsMustMatch'),
											],
										};
									});
									return;
								}

								try {
									await userResetPasswordStore.submit();
								} catch (error: any) {
									// Validation errors and an expired link are shown on the page itself.
									const status = error.response?.status;
									if (status !== 400 && status !== 404)
										showErrorMessage(
											error.response && error.response.status
												? getReasonPhrase(error.response.status)
												: t(
														'ViewRes.User:ResetPassword.UnableToProcessRequest',
												  ),
										);

									return;
								}

								showSuccessMessage(
									t('ViewRes.User:ResetPassword.PasswordReset'),
								);
								navigate('/');

								await vdb.refresh();
							}}
						>
							<div className="editor-label">
								<label htmlFor="newPass">
									{t('ViewRes.User:MySettings.NewPass')}
								</label>
							</div>
							<div className="editor-field">
								<input
									type="password"
									id="newPass"
									autoComplete="new-password"
									value={userResetPasswordStore.newPass}
									onChange={(e): void =>
										runInAction(() => {
											userResetPasswordStore.newPass = e.target.value;
										})
									}
								/>{' '}
								{userResetPasswordStore.errors?.newPass && (
									<span className="field-validation-error">
										{userResetPasswordStore.errors.newPass[0]}
									</span>
								)}
							</div>

							<div className="editor-label">
								<label htmlFor="newPassAgain">
									{t('ViewRes.User:MySettings.NewPassAgain')}
								</label>
							</div>
							<div className="editor-field">
								<input
									type="password"
									id="newPassAgain"
									autoComplete="new-password"
									value={userResetPasswordStore.newPassAgain}
									onChange={(e): void =>
										runInAction(() => {
											userResetPasswordStore.newPassAgain = e.target.value;
										})
									}
								/>{' '}
								{userResetPasswordStore.errors?.newPassAgain && (
									<span className="field-validation-error">
										{userResetPasswordStore.errors.newPassAgain[0]}
									</span>
								)}
							</div>

							<br />
							<p>
								<Button
									type="submit"
									variant="primary"
									disabled={userResetPasswordStore.submitting}
								>
									{t('ViewRes.User:MySettings.ChangePassword')}
								</Button>
							</p>
						</form>
					</>
				)}
			</Layout>
		);
	},
);

const UserResetPassword = (): React.ReactElement => {
	const { requestId } = useParams();

	const [userResetPasswordStore] = React.useState(
		() => new UserResetPasswordStore(userRepo, requestId!),
	);

	return (
		<UserResetPasswordLayout userResetPasswordStore={userResetPasswordStore} />
	);
};

export default UserResetPassword;
